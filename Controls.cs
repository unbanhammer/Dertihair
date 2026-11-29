using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CrosshairDot;

/// <summary>Small color helpers for the hover accent highlight.</summary>
internal static class UiColors
{
    public static Color Mix(Color from, Color to, float amount) => Color.FromArgb(
        (int)Math.Round(from.R + (to.R - from.R) * amount),
        (int)Math.Round(from.G + (to.G - from.G) * amount),
        (int)Math.Round(from.B + (to.B - from.B) * amount));
}

/// <summary>system24 uses DM Mono; use the closest installed monospace face.</summary>
internal static class UiFont
{
    public const string Family = "Cascadia Mono";

    public static Font Make(float size, bool bold = false) =>
        new Font(Family, size, bold ? FontStyle.Bold : FontStyle.Regular);
}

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
    public int CornerRadius { get; set; } = 0;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // system24 is flat: solid background, square panels, 2px neutral border.
        base.OnPaintBackground(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        using var border = new Pen(Theme.Border, 2f);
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
    private bool pressed;

    private const int LiftPx = 5;
    private readonly System.Windows.Forms.Timer animTimer = new() { Interval = 15 };
    private float hoverProgress, pressProgress;

    /// <summary>Eased 0..1 hover state (roughly 0.2s, like system24 transitions).</summary>
    protected float HoverProgress => hoverProgress;

    /// <summary>Top inset inside the control: 5 px at rest, 0 px on hover.
    /// Content rises inside its own bounds, so nothing is ever clipped away.</summary>
    protected float LiftInset => Math.Max(0f, LiftPx * DeviceDpi / 96f * (1f - Mth.Clamp(hoverProgress, 0f, 1f)));

    protected HoverControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        Cursor = Cursors.Hand;
        animTimer.Tick += (_, _) =>
        {
            float hoverTarget = Hover ? 1f : 0f;
            float pressTarget = pressed ? 1f : 0f;
            hoverProgress += (hoverTarget - hoverProgress) * 0.24f;
            pressProgress += (pressTarget - pressProgress) * 0.30f;
            if (Math.Abs(hoverProgress - hoverTarget) < 0.004f &&
                Math.Abs(pressProgress - pressTarget) < 0.004f)
            {
                hoverProgress = hoverTarget;
                pressProgress = pressTarget;
                animTimer.Stop();
            }
            Invalidate();
        };
        Disposed += (_, _) => animTimer.Dispose();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover = true; animTimer.Start(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover = false; pressed = false; animTimer.Start(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        pressed = true;
        animTimer.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!pressed) return;
        pressed = false;
        animTimer.Start();
    }

    /// <summary>Called when a page is hidden so nothing comes back half-animated.</summary>
    public virtual void ResetAnimations()
    {
        Hover = false;
        pressed = false;
        hoverProgress = pressProgress = 0f;
        animTimer.Stop();
        Invalidate();
    }

    /// <summary>Short press squash around the centre; stays strictly inside the control bounds.</summary>
    protected void ApplyPress(Graphics g)
    {
        if (pressProgress <= 0f) return;
        float scale = 1f - 0.05f * Mth.Clamp(pressProgress, 0f, 1f);
        g.TranslateTransform(Width / 2f, Height / 2f);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-Width / 2f, -Height / 2f);
    }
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
        set { minimum = value; if (maximum < minimum) maximum = minimum; Value = Mth.Clamp(this.value, minimum, maximum); Invalidate(); }
    }

    public int Maximum
    {
        get => maximum;
        set { maximum = Math.Max(value, minimum); Value = Mth.Clamp(this.value, minimum, maximum); Invalidate(); }
    }

    public int Value
    {
        get => value;
        set
        {
            int next = Mth.Clamp(value, Minimum, Maximum);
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
        ApplyPress(e.Graphics);
        float s = DeviceDpi / 96f;
        float left = 9f * s;
        float right = Width - 10f * s;
        float inset = LiftInset;
        float y = inset + (Height - inset) / 2f;
        float ratio = Maximum == Minimum ? 0f : (Value - Minimum) / (float)(Maximum - Minimum);
        float thumbX = left + (right - left) * ratio;
        Color accent = dragging ? Theme.Accent : UiColors.Mix(Theme.Fill, Theme.Accent, HoverProgress);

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
        float ratio = Mth.Clamp((x - left) / (right - left), 0f, 1f);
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
        ApplyPress(e.Graphics);
        float inset = LiftInset;
        float avail = Height - inset;
        float diameter = Math.Min(Width, avail) - 10;
        float x = (Width - diameter) / 2f;
        float y = inset + (avail - diameter) / 2f;
        float cy = y + diameter / 2f;
        Color hoverEdge = UiColors.Mix(Theme.Border, Theme.Accent, HoverProgress);

        if (IsAdd)
        {
            using var dash = new Pen(hoverEdge, 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(dash, x, y, diameter, diameter);
            using var plus = new Pen(hoverEdge, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float c = diameter / 4f;
            g.DrawLine(plus, Width / 2f - c, cy, Width / 2f + c, cy);
            g.DrawLine(plus, Width / 2f, cy - c, Width / 2f, cy + c);
            return;
        }

        using var brush = new SolidBrush(SwatchColor);
        g.FillEllipse(brush, x, y, diameter, diameter);

        Color ring = Selected ? Theme.Text : hoverEdge;
        float width = Selected || HoverProgress > 0.1f ? 2f : 1f;
        float pad = Selected || HoverProgress > 0.1f ? 3f : 0f;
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
        ApplyPress(e.Graphics);
        float inset = LiftInset;
        var card = new RectangleF(0, inset, Width - 1, Height - 1 - inset);
        Color baseFill = Selected ? Theme.SelFill : UiColors.Mix(Theme.Bg, Theme.Accent, 0.12f * HoverProgress);
        using var fill = new SolidBrush(baseFill);
        g.FillRectangle(fill, card);
        Color edge = Selected ? Theme.Accent : UiColors.Mix(Theme.Border, Theme.Accent, 0.35f * HoverProgress);
        using (var border = new Pen(edge, 2f))
            g.DrawRectangle(border, card.X, card.Y, card.Width, card.Height);

        int textY = (int)Math.Round(inset);
        var textRect = new Rectangle(0, textY, Width, Height - textY);
        if (DotColor is Color dot)
        {
            float s = DeviceDpi / 96f;
            float d = 12f * s;
            using var b = new SolidBrush(dot);
            g.FillEllipse(b, 14f * s, card.Y + card.Height / 2f - d / 2f, d, d);
            textRect = new Rectangle((int)(30 * s), textY, Width - (int)(30 * s), Height - textY);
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
    private float knobProgress;
    private readonly System.Windows.Forms.Timer knobTimer = new() { Interval = 15 };
    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            knobTimer.Start();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch()
    {
        Size = new Size(46, 24);
        knobTimer.Tick += (_, _) =>
        {
            float target = isChecked ? 1f : 0f;
            knobProgress += (target - knobProgress) * 0.24f;
            if (Math.Abs(target - knobProgress) < 0.004f)
            {
                knobProgress = target;
                knobTimer.Stop();
            }
            Invalidate();
        };
        Disposed += (_, _) => knobTimer.Dispose();
    }

    public override void ResetAnimations()
    {
        base.ResetAnimations();
        knobProgress = isChecked ? 1f : 0f;
        knobTimer.Stop();
        Invalidate();
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        ApplyPress(e.Graphics);
        float inset = LiftInset;
        var rect = new RectangleF(1, 1 + inset, Width - 3, Height - 3 - inset);
        using var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, rect.Height, rect.Height, 90, 180);
        path.AddArc(rect.Right - rect.Height, rect.Y, rect.Height, rect.Height, 270, 180);
        path.CloseFigure();

        Color fill = UiColors.Mix(Theme.Bg, Theme.Accent, 0.10f + 0.90f * Mth.Clamp(knobProgress, 0f, 1f));
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        Color edge = UiColors.Mix(Theme.Border, Theme.Accent, Math.Max(HoverProgress, knobProgress));
        using (var border = new Pen(edge, 1.5f))
            g.DrawPath(border, path);

        float knob = rect.Height - 8;
        float leftX = rect.X + 4f;
        float rightX = rect.Right - knob - 4f;
        float kx = leftX + (rightX - leftX) * Mth.Clamp(knobProgress, -0.05f, 1.05f);
        Color knobColor = knobProgress > 0.5f ? (Theme.IsLight ? Color.White : Color.Black) : Theme.Dim;
        using (var kb = new SolidBrush(knobColor))
            g.FillEllipse(kb, kx, rect.Y + 4f, knob, knob);
    }
}

/// <summary>Shared accent underline that glides between tabs on switch.</summary>
public sealed class TabIndicator : Control
{
    public TabIndicator()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        Enabled = false;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var brush = new SolidBrush(Theme.Accent);
        e.Graphics.FillRectangle(brush, 0, 0, Width, Height);
    }
}

public sealed class TabButton : HoverControl
{
    private static readonly Font TabFont = UiFont.Make(9.5f, true);
    public bool Active { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        ApplyPress(e.Graphics);
        float inset = LiftInset;
        int y = (int)Math.Round(inset);
        var rect = new Rectangle(0, y, Width, Height - y);
        Color c = Active ? Theme.Text : UiColors.Mix(Theme.Dim, Theme.Accent, HoverProgress);
        TextRenderer.DrawText(e.Graphics, Text, TabFont, rect, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

public sealed class CaptionButton : HoverControl
{
    public bool IsClose { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        ApplyPress(e.Graphics);
        Color color = UiColors.Mix(Theme.Dim, Theme.Accent, HoverProgress);
        using var pen = new Pen(color, 1.6f + 0.6f * HoverProgress) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float inset = LiftInset;
        float cx = Width / 2f, cy = inset + (Height - inset) / 2f, d = 6f * DeviceDpi / 96f;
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
    private const int Lift = 5;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private float hoverProgress, pressProgress;
    private bool hovering, pressed;
    private bool selected;
    private float textWidth = -1f;
    private static readonly Font TileFont = UiFont.Make(8.5f);

    public ReticlePreset Preset { get; }
    public Color AccentColor { get; set; } = Color.White;
    public bool Favorite { get; set; }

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
            float hoverTarget = hovering ? 1f : 0f;
            float pressTarget = pressed ? 1f : 0f;
            hoverProgress += (hoverTarget - hoverProgress) * 0.24f;
            pressProgress += (pressTarget - pressProgress) * 0.30f;
            if (Math.Abs(hoverProgress - hoverTarget) < 0.004f &&
                Math.Abs(pressProgress - pressTarget) < 0.004f)
            {
                hoverProgress = hoverTarget;
                pressProgress = pressTarget;
                timer.Stop();
            }
            Invalidate();
        };
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; timer.Start(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; pressed = false; timer.Start(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        pressed = true;
        timer.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!pressed) return;
        pressed = false;
        timer.Start();
    }

    /// <summary>Called when the tab page is hidden, so the tile never comes back mid-animation.</summary>
    public void ResetAnimations()
    {
        hovering = false;
        pressed = false;
        hoverProgress = pressProgress = 0f;
        timer.Stop();
        Invalidate();
    }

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
        // The card is drawn inside the control and rises on hover, so nothing is clipped and the hit area stays fixed.
        float inset = Math.Max(0f, lift * (1f - Mth.Clamp(hoverProgress, 0f, 1f)));
        float top = inset + 1f + 2f * pressProgress;
        float height = Height - inset - 2f - 4f * pressProgress;

        bool active = hoverProgress > 0.5f;
        Color edge = Selected ? Theme.Accent : UiColors.Mix(Theme.Border, Theme.Accent, hoverProgress);
        Color fillColor = Selected ? Theme.SelFill : UiColors.Mix(Theme.Bg, Theme.Accent, 0.12f * hoverProgress);
        using var fill = new SolidBrush(fillColor);
        g.FillRectangle(fill, 1, top, Width - 3, height);
        using (var border = new Pen(edge, 2f))
            g.DrawRectangle(border, 1, top, Width - 3, height);

        if (Selected)
        {
            using var mark = new SolidBrush(Theme.Accent);
            g.FillEllipse(mark, Width - 16f * s, top + 7f * s, 6f * s, 6f * s);
        }
        if (Favorite)
        {
            using var star = new SolidBrush(Theme.Accent);
            g.FillEllipse(star, 7f * s, top + 7f * s, 5f * s, 5f * s);
        }

        float iconSize = Math.Min(Preset.Size * 0.72f, 16f) * s;
        float iconThickness = Math.Max(1.2f, Preset.Thickness * 0.8f) * s;
        ReticleRenderer.Draw(g, Width / 2f, top + 19f * s,
            Preset.Style, iconSize, iconThickness, Preset.Gap * 0.65f * s,
            AccentColor, 100);

        if (textWidth < 0) textWidth = g.MeasureString(Preset.Name, TileFont).Width;
        using var textBrush = new SolidBrush(Selected ? Theme.Text : UiColors.Mix(Theme.Dim, Theme.Text, hoverProgress));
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
        Color canvas = Theme.IsLight ? Color.FromArgb(205, 205, 210) : Color.Black;
        e.Graphics.Clear(canvas);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var edge = new Pen(Theme.Border, 1f))
            e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);

        Color guideColor = Theme.IsLight ? Color.FromArgb(75, 75, 85) : Color.FromArgb(34, 255, 255, 255);
        using (var guide = new Pen(guideColor, 1f))
        {
            e.Graphics.DrawLine(guide, Width / 2f, 1, Width / 2f, Height - 2);
            e.Graphics.DrawLine(guide, 1, Height / 2f, Width - 2, Height / 2f);
        }

        if (!Settings.IsSelected)
        {
            TextRenderer.DrawText(e.Graphics, "Прицел не выбран", Font, new Rectangle(0, Height / 2 + 14, Width, 24),
                Theme.IsLight ? Color.FromArgb(90, 90, 100) : Color.FromArgb(150, 150, 160),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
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

/// <summary>Transparent veil used to fade a page in when tabs are switched.</summary>
public sealed class FadeVeil : Control
{
    public int Alpha { get; set; }

    public FadeVeil()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Alpha <= 0) return;
        using var veil = new SolidBrush(Color.FromArgb(Alpha, Theme.Bg));
        e.Graphics.FillRectangle(veil, ClientRectangle);
    }
}

/// <summary>One cached bitmap slides over the new page: smooth tabs without moving hundreds of child controls.</summary>
public sealed class SlideLayer : Control
{
    public Bitmap? Snapshot { get; set; }
    public Bitmap? BackSnapshot { get; set; }
    public int OffsetX { get; set; }

    public SlideLayer()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Enabled = false;
        TabStop = false;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Always paint an opaque theme background first — otherwise Windows shows black in the gaps.
        e.Graphics.Clear(Theme.Bg);
        if (BackSnapshot != null)
            e.Graphics.DrawImage(BackSnapshot, new Rectangle(0, 0, BackSnapshot.Width, BackSnapshot.Height));
        if (Snapshot != null && OffsetX != 0)
            e.Graphics.DrawImage(Snapshot, new Rectangle(OffsetX, 0, Snapshot.Width, Snapshot.Height));
    }
}

/// <summary>Translucent ghost of the previous scroll frame — a cheap motion blur trail.</summary>
public sealed class MotionBlurOverlay : Control
{
    public Bitmap? Image;
    public int ShiftY;
    public int Alpha;

    public MotionBlurOverlay()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Enabled = false;
        TabStop = false;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Image == null || Alpha <= 0) return;
        var attributes = new ImageAttributes();
        var matrix = new ColorMatrix { Matrix33 = Alpha / 255f };
        attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        e.Graphics.DrawImage(Image, new Rectangle(0, ShiftY, Image.Width, Image.Height),
            0, 0, Image.Width, Image.Height, GraphicsUnit.Pixel, attributes);
        attributes.Dispose();
    }
}

/// <summary>Clipping viewport for the catalog: content is scrolled by moving one panel, no layout reflow.</summary>
public sealed class ClipPanel : Panel
{
    public ClipPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var brush = new SolidBrush(Theme.Bg);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}

/// <summary>Thin system24-style scrollbar with an accent thumb.</summary>
public sealed class CatalogScrollBar : Control
{
    private bool dragging;
    private int dragOffset;
    private int value, maximum = 1, viewport = 1;

    public event EventHandler? ValueChanged;

    public int Maximum
    {
        get => maximum;
        set { maximum = Math.Max(1, value); Clamp(); Invalidate(); }
    }

    public int Viewport
    {
        get => viewport;
        set { viewport = Math.Max(1, value); Clamp(); Invalidate(); }
    }

    public int MaxValue => Math.Max(0, maximum - viewport);

    public int Value
    {
        get => value;
        set
        {
            int next = Mth.Clamp(value, 0, MaxValue);
            if (next == this.value) return;
            this.value = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public CatalogScrollBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        Cursor = Cursors.Hand;
    }

    private void Clamp()
    {
        if (value > MaxValue) { value = MaxValue; ValueChanged?.Invoke(this, EventArgs.Empty); }
    }

    private Rectangle ThumbRect()
    {
        int track = Height - 6;
        if (MaxValue <= 0) return new Rectangle(3, 3, Width - 6, track);
        int thumbH = Math.Max(22, track * viewport / maximum);
        int y = 3 + (track - thumbH) * value / MaxValue;
        return new Rectangle(3, y, Width - 6, thumbH);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        using (var bg = new SolidBrush(Theme.Bg))
            g.FillRectangle(bg, 0, 0, Width, Height);
        using (var border = new Pen(Theme.Border, 1f))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        var thumb = ThumbRect();
        Color fill = dragging ? UiColors.Mix(Theme.Accent, Color.White, 0.18f) : Theme.Accent;
        using var brush = new SolidBrush(fill);
        g.FillRectangle(brush, thumb);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var thumb = ThumbRect();
        if (thumb.Contains(e.Location))
        {
            dragging = true;
            dragOffset = e.Y - thumb.Y;
            Capture = true;
        }
        else
        {
            Value += e.Y < thumb.Y ? -Math.Max(1, viewport - 40) : Math.Max(1, viewport - 40);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging || MaxValue <= 0) return;
        int track = Height - 6;
        int thumbH = Math.Max(22, track * viewport / maximum);
        int y = e.Y - dragOffset - 3;
        Value = y * MaxValue / Math.Max(1, track - thumbH);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!dragging) return;
        dragging = false;
        Capture = false;
        Invalidate();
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
            e.Graphics.FillRectangle(accent, 0, 2, 4, Math.Max(4, Height - 4));
            rect = new Rectangle(12, 0, Width - 12, Height);
        }
        Color color = Accent ? Theme.Accent : Dim ? Theme.Dim : Theme.Text;
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, color, flags);
    }
}
