using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairDot;

public sealed class DotOverlay : Form
{
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int Width, Height; public SIZE(int width, int height) { Width = width; Height = height; } }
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
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int maxCount);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
    private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;

    private readonly System.Windows.Forms.Timer watchTimer = new() { Interval = 250 };

    private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    private WinEventProc? winEventProc;   // kept in a field so the GC does not collect the callback
    private IntPtr foregroundHook = IntPtr.Zero;

    private UserSettings? currentSettings;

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

    public DotOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = BoxRect();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        watchTimer.Tick += (_, _) => WatchTick();
    }

    // The overlay is only a small square in the middle of the primary screen:
    // far less memory and work than a full-screen layered window.
    private const int Box = 400;

    private static Rectangle PrimaryBounds => Screen.PrimaryScreen?.Bounds ?? SystemInformation.VirtualScreen;

    // Screen the reticle is centred on: the primary one, or the one with a full-screen game on it.
    private Rectangle targetScreen = PrimaryBounds;

    private Rectangle BoxRect() => new Rectangle(
        targetScreen.Left + (targetScreen.Width - Box) / 2,
        targetScreen.Top + (targetScreen.Height - Box) / 2, Box, Box);

    /// <summary>The bounds of the monitor covered by the foreground full-screen window, if there is one.</summary>
    private static Rectangle? FindFullscreen(out bool ours)
    {
        ours = false;
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == OwnPid) { ours = true; return null; }

        var cls = new StringBuilder(64);
        GetClassName(hwnd, cls, cls.Capacity);
        string name = cls.ToString();
        if (name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd") return null;

        if (!GetWindowRect(hwnd, out RECT r)) return null;
        Rectangle b = Screen.FromHandle(hwnd).Bounds;
        bool covers = r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        return covers ? b : (Rectangle?)null;
    }

    // Keeps the overlay above full-screen / borderless windows and follows them to another monitor.
    private void WatchTick()
    {
        if (!IsHandleCreated || !Visible) return;

        Rectangle? full = FindFullscreen(out bool ours);
        Rectangle desired = full ?? (ours ? targetScreen : PrimaryBounds);
        if (desired != targetScreen)
        {
            targetScreen = desired;
            Bounds = BoxRect();
            RenderOverlay();
        }

        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        if (!IsHandleCreated) return;
        try
        {
            BeginInvoke(new Action(() =>
            {
                targetScreen = PrimaryBounds;
                Bounds = BoxRect();
                RenderOverlay();
            }));
        }
        catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            if (foregroundHook != IntPtr.Zero) { UnhookWinEvent(foregroundHook); foregroundHook = IntPtr.Zero; }
            watchTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = BoxRect();
        watchTimer.Start();

        // Re-raise the overlay the instant another window (e.g. a game) becomes the foreground window.
        winEventProc = (_, _, _, _, _, _, _) => WatchTick();
        foregroundHook = SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, winEventProc, 0, 0, 0 /* WINEVENT_OUTOFCONTEXT */);
        if (currentSettings != null) Apply(currentSettings);
    }

    public void Apply(UserSettings settings)
    {
        currentSettings = new UserSettings
        {
            Style = settings.Style,
            Size = settings.Size,
            Thickness = settings.Thickness,
            Gap = settings.Gap,
            Opacity = settings.Opacity,
            ColorArgb = settings.ColorArgb,
            HasSelection = settings.HasSelection,
            CustomGrid = settings.CustomGrid,
            CustomScale = settings.CustomScale
        };
        RenderOverlay();
    }

    private void RenderOverlay()
    {
        if (!IsHandleCreated || !Visible || currentSettings == null) return;

        Rectangle area = BoxRect();
        int width = area.Width, height = area.Height;

        BITMAPINFO info = new()
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
                biSizeImage = (uint)(width * height * 4)
            }
        };

        IntPtr screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero) return;
        IntPtr memoryDc = IntPtr.Zero, dib = IntPtr.Zero, oldBitmap = IntPtr.Zero;

        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero) return;
            dib = CreateDIBSection(screenDc, ref info, 0, out IntPtr dibBits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || dibBits == IntPtr.Zero) return;

            // Draw straight into the DIB memory: no intermediate bitmap and no copying.
            using (var bitmap = new Bitmap(width, height, width * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, dibBits))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (currentSettings.IsSelected)
                    ReticleRenderer.Draw(g, width / 2f, height / 2f,
                        currentSettings.Style, currentSettings.EffectiveSize, currentSettings.Thickness,
                        currentSettings.Gap, Color.FromArgb(currentSettings.ColorArgb), currentSettings.Opacity,
                        currentSettings.CustomGrid);
            }

            oldBitmap = SelectObject(memoryDc, dib);
            if (oldBitmap == IntPtr.Zero) return;

            var destination = new POINT(area.Left, area.Top);
            var source = new POINT(0, 0);
            var size = new SIZE(width, height);
            var blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AC_SRC_ALPHA
            };
            UpdateLayeredWindow(Handle, screenDc, ref destination, ref size, memoryDc,
                ref source, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero && memoryDc != IntPtr.Zero) SelectObject(memoryDc, oldBitmap);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
