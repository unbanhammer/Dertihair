using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CrosshairDot;

/// <summary>Panel that shows the animated form background through itself.</summary>
public class TransPanel : Panel
{
    public TransPanel()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => ParticleField.PaintBackground(this, e.Graphics);
}

public sealed class TransFlow : FlowLayoutPanel
{
    public TransFlow()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => ParticleField.PaintBackground(this, e.Graphics);
}

/// <summary>Outlined card: transparent inside, rounded outline.</summary>
public sealed class GlassPanel : TransPanel
{
    public int CornerRadius { get; set; } = 12;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        using var border = new Pen(Theme.Border, 1f);
        e.Graphics.DrawPath(border, path);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public abstract class HoverControl : Control
{
    protected bool Hover;

    protected HoverControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover = false; Invalidate(); }
}

public sealed class GlassSlider : HoverControl
{
    private int minimum;
    private int maximum = 100;
    private int value;
    private bool dragging;

    public event EventHandler? ValueChanged;

    public int Minimum
    {
        get => minimum;
        set { minimum = value; if (maximum < minimum) maximum = minimum; Value = Math.Clamp(this.value, minimum, maximum); Invalidate(); }
    }

    public int Maximum
    {
        get => maximum;
        set { maximum = Math.Max(value, minimum); Value = Math.Clamp(this.value, minimum, maximum); Invalidate(); }
    }

    public int Value
    {
        get => value;
        set
        {
            int next = Math.Clamp(value, Minimum, Maximum);
            if (this.value == next) return;
            this.value = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public GlassSlider() { Height = 34; }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        float left = 9f * s;
        float right = Width - 10f * s;
        float y = Height / 2f;
        float ratio = Maximum == Minimum ? 0f : (Value - Minimum) / (float)(Maximum - Minimum);
        float thumbX = left + (right - left) * ratio;
        bool active = Hover || dragging;
        Color accent = active ? Theme.Accent : Theme.Fill;

        using var track = new Pen(Theme.Track, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var progress = new Pen(accent, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLine(track, left, y, right, y);
        e.Graphics.DrawLine(progress, left, y, thumbX, y);

        using var thumbFill = new SolidBrush(Theme.Bg);
        using var thumbEdge = new Pen(accent, 1.6f);
        e.Graphics.FillEllipse(thumbFill, thumbX - 6 * s, y - 6 * s, 12 * s, 12 * s);
        e.Graphics.DrawEllipse(thumbEdge, thumbX - 6 * s, y - 6 * s, 12 * s, 12 * s);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        dragging = true;
        Capture = true;
        UpdateValueFromMouse(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging) UpdateValueFromMouse(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        dragging = false;
        Capture = false;
        Invalidate();
    }

    private void UpdateValueFromMouse(int x)
    {
        float s = DeviceDpi / 96f;
        float left = 9f * s;
        float right = Math.Max(left + 1, Width - 10f * s);
        float ratio = Math.Clamp((x - left) / (right - left), 0f, 1f);
        Value = Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
    }
}

public sealed class ColorSwatch : HoverControl
{
    public Color SwatchColor { get; set; } = Color.White;
    public bool Selected { get; set; }
    public bool IsAdd { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float diameter = Math.Min(Width, Height) - 10;
        float x = (Width - diameter) / 2f;
        float y = (Height - diameter) / 2f;

        if (IsAdd)
        {
            using var dash = new Pen(Hover ? Theme.Accent : Theme.Border, 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(dash, x, y, diameter, diameter);
            using var plus = new Pen(Hover ? Theme.Accent : Theme.Dim, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float c = diameter / 4f;
            g.DrawLine(plus, Width / 2f - c, Height / 2f, Width / 2f + c, Height / 2f);
            g.DrawLine(plus, Width / 2f, Height / 2f - c, Width / 2f, Height / 2f + c);
            return;
        }

        using var brush = new SolidBrush(SwatchColor);
        g.FillEllipse(brush, x, y, diameter, diameter);

        Color ring = Hover ? Theme.Accent : Selected ? Theme.Text : Theme.Border;
        float width = Hover || Selected ? 2f : 1f;
        float pad = Hover || Selected ? 3f : 0f;
        using var outline = new Pen(ring, width);
        g.DrawEllipse(outline, x - pad, y - pad, diameter + pad * 2, diameter + pad * 2);
    }
}

public sealed class HoverButton : HoverControl
{
    public bool Selected { get; set; }
    public Color? DotColor { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(Selected ? Theme.SelFill : Theme.Bg))
            g.FillRectangle(fill, 0, 0, Width - 1, Height - 1);
        Color edge = Hover ? Theme.Accent : Selected ? Theme.Text : Theme.Border;
        using (var border = new Pen(edge, Selected || Hover ? 1.5f : 1f))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        var textRect = ClientRectangle;
        if (DotColor is Color dot)
        {
            float s = DeviceDpi / 96f;
            float d = 12f * s;
            using var b = new SolidBrush(dot);
            g.FillEllipse(b, 14f * s, (Height - d) / 2f, d, d);
            textRect = new Rectangle((int)(30 * s), 0, Width - (int)(30 * s), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }

        TextRenderer.DrawText(g, Text, Font, textRect, Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

public sealed class ToggleSwitch : HoverControl
{
    private bool isChecked;
    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch() { Size = new Size(46, 24); }

    protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(1, 1, Width - 3, Height - 3);
        float r = rect.Height / 2f;
        using var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, rect.Height, rect.Height, 90, 180);
        path.AddArc(rect.Right - rect.Height, rect.Y, rect.Height, rect.Height, 270, 180);
        path.CloseFigure();

        using (var fill = new SolidBrush(isChecked ? Theme.Accent : Theme.Bg))
            g.FillPath(fill, path);
        using (var border = new Pen(Hover ? Theme.Accent : isChecked ? Theme.Accent : Theme.Border, 1.5f))
            g.DrawPath(border, path);

        float knob = rect.Height - 8;
        float kx = isChecked ? rect.Right - knob - 4 : rect.X + 4;
        using var knobBrush = new SolidBrush(isChecked ? (Theme.IsLight ? Color.White : Color.Black) : Theme.Dim);
        g.FillEllipse(knobBrush, kx, rect.Y + 4, knob, knob);
    }
}

public sealed class TabButton : HoverControl
{
    private static readonly Font TabFont = new("Segoe UI Semibold", 9F, FontStyle.Regular, GraphicsUnit.Point);
    public bool Active { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color c = Active ? Theme.Text : Hover ? Theme.Accent : Theme.Dim;
        TextRenderer.DrawText(e.Graphics, Text, TabFont, ClientRectangle, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Active || Hover)
        {
            using var line = new Pen(Active ? Theme.Accent : Theme.Border, 2f);
            e.Graphics.DrawLine(line, 14, Height - 2, Width - 14, Height - 2);
        }
    }
}

public sealed class CaptionButton : HoverControl
{
    public bool IsClose { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Hover ? Theme.Accent : Theme.Dim, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = Width / 2f, cy = Height / 2f, d = 6f * DeviceDpi / 96f;
        if (IsClose)
        {
            g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
            g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d);
        }
        else
        {
            g.DrawLine(pen, cx - d, cy, cx + d, cy);
        }
    }
}

public sealed class LogoControl : Control
{
    public LogoControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(Theme.Bg))
            g.FillRectangle(fill, 1, 1, Width - 3, Height - 3);
        using (var border = new Pen(Theme.Border, 1.5f))
            g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);

        float cx = Width / 2f, cy = Height / 2f, u = Width / 32f;
        using var pen = new Pen(Theme.Accent, 2.2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, cx, cy - 11 * u, cx, cy - 5 * u);
        g.DrawLine(pen, cx, cy + 5 * u, cx, cy + 11 * u);
        g.DrawLine(pen, cx - 11 * u, cy, cx - 5 * u, cy);
        g.DrawLine(pen, cx + 5 * u, cy, cx + 11 * u, cy);
        using var dot = new SolidBrush(Theme.Accent);
        g.FillEllipse(dot, cx - 2 * u, cy - 2 * u, 4 * u, 4 * u);
    }
}

public sealed class PresetTile : Control
{
    private const int Lift = 3;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private float hoverProgress;
    private bool hovering;
    private bool selected;
    private float textWidth = -1f;
    private static readonly Font TileFont = new("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);

    public ReticlePreset Preset { get; }
    public Color AccentColor { get; set; } = Color.White;

    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public PresetTile(ReticlePreset preset)
    {
        Preset = preset;
        TabStop = false;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        timer.Tick += (_, _) =>
        {
            float target = hovering ? 1f : 0f;
            hoverProgress += Math.Sign(target - hoverProgress) * 0.25f;
            if (Math.Abs(target - hoverProgress) < 0.01f) { hoverProgress = target; timer.Stop(); }
            Invalidate();
        };
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; timer.Start(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; timer.Start(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float s = DeviceDpi / 96f;
        float lift = Lift * s;
        // The card is drawn inside the control and moves up on hover, so the hit area never changes (no flicker).
        float top = lift + 1f - lift * hoverProgress;
        float height = Height - lift * 2f - 2f;

        bool active = hoverProgress > 0.5f;
        Color edge = active ? Theme.Accent : Selected ? Theme.Text : Theme.Border;
        using (var fill = new SolidBrush(Selected ? Theme.SelFill : Theme.Bg))
            g.FillRectangle(fill, 1, top, Width - 3, height);
        using (var border = new Pen(edge, Selected || active ? 1.5f : 1f))
            g.DrawRectangle(border, 1, top, Width - 3, height);

        if (Selected)
        {
            using var mark = new SolidBrush(Theme.Accent);
            g.FillEllipse(mark, Width - 16f * s, top + 7f * s, 6f * s, 6f * s);
        }

        float iconSize = Math.Min(Preset.Size * 0.72f, 16f) * s;
        float iconThickness = Math.Max(1.2f, Preset.Thickness * 0.8f) * s;
        ReticleRenderer.Draw(g, Width / 2f, top + 19f * s,
            Preset.Style, iconSize, iconThickness, Preset.Gap * 0.65f * s,
            AccentColor, 100);

        if (textWidth < 0) textWidth = g.MeasureString(Preset.Name, TileFont).Width;
        using var textBrush = new SolidBrush(Selected || active ? Theme.Text : Theme.Dim);
        g.DrawString(Preset.Name, TileFont, textBrush, (Width - textWidth) / 2f, top + 37f * s);
    }
}

public sealed class PreviewControl : Control
{
    public UserSettings Settings { get; set; } = new();

    public PreviewControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Black;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.Black);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var edge = new Pen(Theme.Border, 1f))
            e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);

        using (var guide = new Pen(Color.FromArgb(34, 255, 255, 255), 1f))
        {
            e.Graphics.DrawLine(guide, Width / 2f, 1, Width / 2f, Height - 2);
            e.Graphics.DrawLine(guide, 1, Height / 2f, Width - 2, Height / 2f);
        }

        if (!Settings.IsSelected)
        {
            TextRenderer.DrawText(e.Graphics, "Прицел не выбран", Font, new Rectangle(0, Height / 2 + 14, Width, 24),
                Color.FromArgb(150, 150, 160), TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            return;
        }

        ReticleRenderer.Draw(e.Graphics, Width / 2f, Height / 2f, Settings.Style,
            Settings.EffectiveSize, Settings.Thickness, Settings.Gap,
            Color.FromArgb(Settings.ColorArgb), Settings.Opacity, Settings.CustomGrid);
    }
}

/// <summary>21x21 pixel canvas for drawing a custom reticle.</summary>
public sealed class PixelGrid : Control
{
    private readonly bool[] cells = new bool[ReticleRenderer.GridN * ReticleRenderer.GridN];
    private bool? paintValue;

    public bool Symmetry { get; set; }
    public event EventHandler? CellsChanged;

    public PixelGrid()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Cross;
        Size = new Size(420, 420);
    }

    public string Serialize()
    {
        var chars = new char[cells.Length];
        for (int i = 0; i < cells.Length; i++) chars[i] = cells[i] ? '1' : '0';
        return new string(chars);
    }

    public void Load(string? data)
    {
        for (int i = 0; i < cells.Length; i++)
            cells[i] = data != null && i < data.Length && data[i] == '1';
        Invalidate();
    }

    private void SetCell(int x, int y, bool value)
    {
        int n = ReticleRenderer.GridN;
        if (x < 0 || y < 0 || x >= n || y >= n) return;
        cells[y * n + x] = value;
    }

    private void PaintAt(MouseEventArgs e)
    {
        int n = ReticleRenderer.GridN;
        int x = (int)(e.X * n / (float)Width);
        int y = (int)(e.Y * n / (float)Height);
        if (x < 0 || y < 0 || x >= n || y >= n) return;
        bool value = paintValue ?? true;
        SetCell(x, y, value);
        if (Symmetry)
        {
            SetCell(n - 1 - x, y, value);
            SetCell(x, n - 1 - y, value);
            SetCell(n - 1 - x, n - 1 - y, value);
        }
        Invalidate();
        CellsChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) paintValue = true;
        else if (e.Button == MouseButtons.Right) paintValue = false;
        else return;
        Capture = true;
        PaintAt(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (paintValue != null) PaintAt(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        paintValue = null;
        Capture = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Black);
        int n = ReticleRenderer.GridN;
        float cw = Width / (float)n, ch = Height / (float)n;

        using (var fill = new SolidBrush(Theme.Accent))
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (cells[y * n + x])
                        g.FillRectangle(fill, x * cw + 1, y * ch + 1, cw - 1, ch - 1);

        using (var grid = new Pen(Color.FromArgb(34, 34, 40), 1f))
            for (int i = 0; i <= n; i++)
            {
                g.DrawLine(grid, i * cw, 0, i * cw, Height);
                g.DrawLine(grid, 0, i * ch, Width, i * ch);
            }

        int mid = n / 2;
        using (var guide = new Pen(Color.FromArgb(90, 90, 100), 1f))
        {
            g.DrawRectangle(guide, mid * cw, mid * ch, cw, ch);
        }
        using (var edge = new Pen(Theme.Border, 1f))
            g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>Light, double-buffered transparent label (no WinForms Label flicker).</summary>
public sealed class FlatLabel : Control
{
    private ContentAlignment align = ContentAlignment.TopLeft;

    private bool bar;

    public bool Dim { get; set; } = true;
    public bool Accent { get; set; }
    public bool AutoSizeToText { get; set; } = true;

    /// <summary>Small accent bar before the text (section titles).</summary>
    public bool Bar
    {
        get => bar;
        set { bar = value; Fit(); Invalidate(); }
    }

    public ContentAlignment TextAlign
    {
        get => align;
        set { align = value; Invalidate(); }
    }

    public FlatLabel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        TabStop = false;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); Invalidate(); }

    private void Fit()
    {
        if (!AutoSizeToText || string.IsNullOrEmpty(Text)) return;
        var size = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        Size = new Size(size.Width + 4 + (bar ? 10 : 0), size.Height + 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping;
        flags |= align switch
        {
            ContentAlignment.TopLeft => TextFormatFlags.Top | TextFormatFlags.Left,
            ContentAlignment.TopCenter => TextFormatFlags.Top | TextFormatFlags.HorizontalCenter,
            ContentAlignment.TopRight => TextFormatFlags.Top | TextFormatFlags.Right,
            ContentAlignment.MiddleLeft => TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
            ContentAlignment.MiddleCenter => TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
            ContentAlignment.MiddleRight => TextFormatFlags.VerticalCenter | TextFormatFlags.Right,
            ContentAlignment.BottomLeft => TextFormatFlags.Bottom | TextFormatFlags.Left,
            ContentAlignment.BottomCenter => TextFormatFlags.Bottom | TextFormatFlags.HorizontalCenter,
            _ => TextFormatFlags.Bottom | TextFormatFlags.Right
        };
        var rect = ClientRectangle;
        if (bar)
        {
            using var accent = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(accent, 0, 2, 3, Math.Max(4, Height - 4));
            rect = new Rectangle(10, 0, Width - 10, Height);
        }
        Color color = Accent ? Theme.Accent : Dim ? Theme.Dim : Theme.Text;
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, color, flags);
    }
}
