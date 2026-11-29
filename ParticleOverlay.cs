using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairDot;

/// <summary>
/// The animated dots-and-lines layer. It is a separate click-through layered window that sits exactly over the main
/// window (owned by it, so it hides/minimises with it) and is drawn by its own thread. The UI is never repainted,
/// so the animation cannot lag the interface, and dragging the window cannot starve the animation.
/// </summary>
public sealed class ParticleOverlay : Form
{
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint ULW_ALPHA = 0x00000002;
    private const int FrameMs = 16;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int Width, Height; public SIZE(int w, int h) { Width = w; Height = h; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst,
        ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

    private readonly ParticleField field = new();
    private readonly ManualResetEvent gate = new(false);
    private readonly object stateLock = new();
    private Thread? thread;
    private volatile bool stop;
    private volatile bool wantRunning;
    private volatile bool needsClockReset = true;
    private bool attached;

    private IntPtr ownerHandle = IntPtr.Zero;
    private IntPtr overlayHandle = IntPtr.Zero;

    // Render-thread-only state.
    private IntPtr memoryDc = IntPtr.Zero, dib = IntPtr.Zero, oldBitmap = IntPtr.Zero, dibBits = IntPtr.Zero;
    private int surfaceW, surfaceH;
    private bool haveLastPos;
    private int lastLeft, lastTop;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    public ParticleOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-32000, -32000, 10, 10);
    }

    /// <summary>Call once the owner window is shown.</summary>
    public void Attach(Form owner)
    {
        if (attached) return;
        attached = true;
        ownerHandle = owner.Handle;
        Owner = owner;                 // an owned window stays directly above its owner and follows hide/minimise
        Show(owner);
        overlayHandle = Handle;
        ApplyRunning();
        StartThread();
    }

    /// <summary>Starts or pauses the animation (UI thread).</summary>
    public void SetRunning(bool run)
    {
        wantRunning = run;
        if (attached) ApplyRunning();
    }

    private void ApplyRunning()
    {
        if (wantRunning)
        {
            needsClockReset = true;
            haveLastPos = false;
            if (!Visible) Show(Owner);
            gate.Set();
        }
        else
        {
            gate.Reset();
            if (Visible) Hide();
        }
    }

    private void StartThread()
    {
        if (thread != null) return;
        thread = new Thread(Run) { IsBackground = true, Name = "Dertihair background", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    private void Run()
    {
        try { timeBeginPeriod(1); } catch { }
        var clock = Stopwatch.StartNew();
        double last = clock.Elapsed.TotalMilliseconds;

        while (!stop)
        {
            gate.WaitOne();
            if (stop) break;

            double start = clock.Elapsed.TotalMilliseconds;
            if (needsClockReset) { last = start; needsClockReset = false; }
            float dt = (float)((start - last) / 16.667);
            last = start;

            try { RenderFrame(dt); } catch { }

            double spent = clock.Elapsed.TotalMilliseconds - start;
            int sleep = (int)(FrameMs - spent);
            Thread.Sleep(sleep > 0 ? sleep : 1);
        }

        ReleaseSurface();
        try { timeEndPeriod(1); } catch { }
    }

    private void RenderFrame(float dt)
    {
        if (overlayHandle == IntPtr.Zero || ownerHandle == IntPtr.Zero) return;
        if (!GetWindowRect(ownerHandle, out RECT r)) return;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w < 50 || h < 50 || w > 6000 || h > 4000) return;
        if (r.Left < -20000) return;      // minimised

        EnsureSurface(w, h);
        if (dibBits == IntPtr.Zero) return;

        // Window dragged around the desktop: the dots thrash around inside it.
        if (haveLastPos)
        {
            int dx = r.Left - lastLeft, dy = r.Top - lastTop;
            if (dx != 0 || dy != 0)
                field.Shake(Mth.Clamp(dx, -60, 60), Mth.Clamp(dy, -60, 60));
        }
        lastLeft = r.Left; lastTop = r.Top; haveLastPos = true;

        GetCursorPos(out POINT cursor);
        field.Resize(w, h);
        field.Step(new PointF(cursor.X - r.Left, cursor.Y - r.Top), dt);

        using (var bitmap = new Bitmap(w, h, w * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, dibBits))
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            field.Draw(g);
        }

        var dst = new POINT(r.Left, r.Top);      // also keeps the layer glued to the window
        var src = new POINT(0, 0);
        var size = new SIZE(w, h);
        // system24-style subtle live background: visible, but never competes with text.
        var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 100, AlphaFormat = 1 };
        UpdateLayeredWindow(overlayHandle, IntPtr.Zero, ref dst, ref size, memoryDc, ref src, 0, ref blend, ULW_ALPHA);
    }

    private void EnsureSurface(int w, int h)
    {
        if (dib != IntPtr.Zero && surfaceW == w && surfaceH == h) return;
        ReleaseSurface();

        var info = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                biWidth = w,
                biHeight = -h,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
                biSizeImage = (uint)(w * h * 4)
            }
        };
        memoryDc = CreateCompatibleDC(IntPtr.Zero);
        dib = CreateDIBSection(IntPtr.Zero, ref info, 0, out dibBits, IntPtr.Zero, 0);
        if (memoryDc == IntPtr.Zero || dib == IntPtr.Zero) { ReleaseSurface(); return; }
        oldBitmap = SelectObject(memoryDc, dib);
        surfaceW = w; surfaceH = h;
    }

    private void ReleaseSurface()
    {
        if (memoryDc != IntPtr.Zero && oldBitmap != IntPtr.Zero) SelectObject(memoryDc, oldBitmap);
        if (dib != IntPtr.Zero) DeleteObject(dib);
        if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
        memoryDc = dib = oldBitmap = dibBits = IntPtr.Zero;
        surfaceW = surfaceH = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !stop)
        {
            stop = true;
            gate.Set();
            thread?.Join(500);
            gate.Dispose();
        }
        base.Dispose(disposing);
    }
}
