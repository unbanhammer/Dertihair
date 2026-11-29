using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CrosshairDot;

public enum ReticleStyle
{
    Dot, Ring, Cross, CrossDot, Square, Diamond, TShape, Ticks, CircleCross, XCross, YShape, Custom
}

public sealed record ReticlePreset(string Name, ReticleStyle Style, int Size, int Thickness, int Gap);

public sealed class StyleParams
{
    public int Size { get; set; }
    public int Thickness { get; set; }
    public int Gap { get; set; }
}

/// <summary>A saved crosshair setup that can be restored with one click.</summary>
public sealed class ReticleProfile
{
    public string Name { get; set; } = "Профиль";
    public ReticleStyle Style { get; set; }
    public int Size { get; set; }
    public int Thickness { get; set; }
    public int Gap { get; set; }
    public int Opacity { get; set; }
    public int ColorArgb { get; set; }
    public int CustomScale { get; set; }
    public string CustomGrid { get; set; } = "";
}

public sealed class UserSettings
{
    // Size / thickness / gap remembered separately for every reticle style.
    public Dictionary<ReticleStyle, StyleParams> PerStyle { get; set; } = new();

    public ReticleStyle Style { get; set; } = ReticleStyle.CrossDot;
    public int Size { get; set; } = 9;
    public int Thickness { get; set; } = 2;
    public int Gap { get; set; } = 5;
    public int Opacity { get; set; } = 100;
    public int ColorArgb { get; set; } = Color.White.ToArgb();

    // null (old settings files) = a reticle was already chosen; false = first launch, nothing chosen yet.
    public bool? HasSelection { get; set; }

    // User-added colours (ARGB ints).
    public List<int> CustomColors { get; set; } = new();

    // Pixel-editor reticle: 21x21 cells, '1' = filled. CustomScale = screen pixels per cell.
    public string CustomGrid { get; set; } = ReticleRenderer.DefaultGrid();
    public int CustomScale { get; set; } = 2;

    public List<ReticleProfile> Profiles { get; set; } = new();
    public List<string> Favorites { get; set; } = new();

    // Per-crosshair sizes, keyed by preset name (two different dots keep different sizes).
    public Dictionary<string, StyleParams> PerPreset { get; set; } = new();

    public string ThemeName { get; set; } = "Чёрная";
    public bool CloseToTray { get; set; } = true;
    public bool AnimatedBackground { get; set; } = true;

    // Discord Rich Presence (application ID from the Discord Developer Portal).
    public bool DiscordRpcEnabled { get; set; } = true;
    public string DiscordAppId { get; set; } = DiscordRpc.PlaceholderId;

    public bool IsSelected => HasSelection != false;

    public float EffectiveSize => Style == ReticleStyle.Custom ? CustomScale : Size;
}

public static class ReticleRenderer
{
    public const int GridN = 21;

    public static string DefaultGrid()
    {
        var sb = new StringBuilder(new string('0', GridN * GridN));
        int c = GridN / 2;
        for (int i = 0; i < GridN; i++)
        {
            int d = Math.Abs(i - c);
            if (d <= 5)
            {
                // Plain cross: one continuous line each way, no gap, no extras.
                sb[c * GridN + i] = '1';
                sb[i * GridN + c] = '1';
            }
        }
        return sb.ToString();
    }

    public static void Draw(Graphics g, float cx, float cy, ReticleStyle style,
        float size, float thickness, float gap, Color color, int opacity, string? customGrid = null)
    {
        int alpha = Mth.Clamp(opacity, 10, 100) * 255 / 100;
        using var brush = new SolidBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        using var pen = new Pen(Color.FromArgb(alpha, color.R, color.G, color.B), Math.Max(0.5f, thickness))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        float half = size / 2f;
        switch (style)
        {
            case ReticleStyle.Dot:
                g.FillEllipse(brush, cx - half, cy - half, size, size);
                break;

            case ReticleStyle.Ring:
                g.DrawEllipse(pen, cx - half, cy - half, size, size);
                break;

            case ReticleStyle.Cross:
                DrawFourArms(g, pen, cx, cy, gap, size);
                break;

            case ReticleStyle.CrossDot:
                DrawFourArms(g, pen, cx, cy, gap, size);
                float dot = Math.Max(thickness * 1.6f, 2.2f);
                g.FillEllipse(brush, cx - dot / 2f, cy - dot / 2f, dot, dot);
                break;

            case ReticleStyle.Square:
                g.DrawRectangle(pen, cx - half, cy - half, size, size);
                break;

            case ReticleStyle.Diamond:
                PointF[] diamond =
                {
                    new(cx, cy - half), new(cx + half, cy),
                    new(cx, cy + half), new(cx - half, cy)
                };
                g.DrawPolygon(pen, diamond);
                break;

            case ReticleStyle.TShape:
                // Classic "T" crosshair: left, right and bottom arms, no top arm.
                float tEnd = gap + size;
                g.DrawLine(pen, cx - gap, cy, cx - tEnd, cy);
                g.DrawLine(pen, cx + gap, cy, cx + tEnd, cy);
                g.DrawLine(pen, cx, cy + gap, cx, cy + tEnd);
                break;

            case ReticleStyle.Ticks:
                float inner = gap + size * 0.12f;
                float outer = inner + size * 0.72f;
                g.DrawLine(pen, cx, cy - inner, cx, cy - outer);
                g.DrawLine(pen, cx, cy + inner, cx, cy + outer);
                g.DrawLine(pen, cx - inner, cy, cx - outer, cy);
                g.DrawLine(pen, cx + inner, cy, cx + outer, cy);
                break;

            case ReticleStyle.CircleCross:
                float ringSize = size * 1.1f;
                g.DrawEllipse(pen, cx - ringSize / 2f, cy - ringSize / 2f, ringSize, ringSize);
                float r = ringSize / 2f;
                g.DrawLine(pen, cx, cy - r - size * 0.25f, cx, cy - r + 1);
                g.DrawLine(pen, cx, cy + r - 1, cx, cy + r + size * 0.25f);
                g.DrawLine(pen, cx - r - size * 0.25f, cy, cx - r + 1, cy);
                g.DrawLine(pen, cx + r - 1, cy, cx + r + size * 0.25f, cy);
                break;

            case ReticleStyle.XCross:
                {
                    float a = gap * 0.7071068f;
                    float b = (gap + size) * 0.7071068f;
                    g.DrawLine(pen, cx - a, cy - a, cx - b, cy - b);
                    g.DrawLine(pen, cx + a, cy - a, cx + b, cy - b);
                    g.DrawLine(pen, cx - a, cy + a, cx - b, cy + b);
                    g.DrawLine(pen, cx + a, cy + a, cx + b, cy + b);
                    break;
                }

            case ReticleStyle.YShape:
                {
                    float a = gap * 0.866f;
                    float b = (gap + size) * 0.866f;
                    float ay = gap * 0.5f;
                    float by = (gap + size) * 0.5f;
                    g.DrawLine(pen, cx, cy - gap, cx, cy - gap - size);
                    g.DrawLine(pen, cx - a, cy + ay, cx - b, cy + by);
                    g.DrawLine(pen, cx + a, cy + ay, cx + b, cy + by);
                    break;
                }

            case ReticleStyle.Custom:
                if (customGrid != null && customGrid.Length >= GridN * GridN)
                {
                    var oldMode = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.None;
                    float cell = Math.Max(1f, (float)Math.Round(size));
                    float x0 = (float)Math.Round(cx - GridN * cell / 2f);
                    float y0 = (float)Math.Round(cy - GridN * cell / 2f);
                    for (int y = 0; y < GridN; y++)
                        for (int x = 0; x < GridN; x++)
                            if (customGrid[y * GridN + x] == '1')
                                g.FillRectangle(brush, x0 + x * cell, y0 + y * cell, cell, cell);
                    g.SmoothingMode = oldMode;
                }
                break;
        }
    }

    private static void DrawFourArms(Graphics g, Pen pen, float cx, float cy, float gap, float length)
    {
        float end = gap + length;
        g.DrawLine(pen, cx, cy - gap, cx, cy - end);
        g.DrawLine(pen, cx, cy + gap, cx, cy + end);
        g.DrawLine(pen, cx - gap, cy, cx - end, cy);
        g.DrawLine(pen, cx + gap, cy, cx + end, cy);
    }
}

public sealed record ThemeDef(string Name, Color Bg, Color Border, Color BorderSoft, Color Accent,
    Color Text, Color Dim, Color Track, Color Fill, Color SelFill, Color Line);

public static class Theme
{
    /// <summary>Exact system24 palette (oklch values converted to sRGB).</summary>
    private static ThemeDef System24(string name, Color accent) => new(name,
        Color.FromArgb(20, 20, 20),     // --bg-4
        Color.FromArgb(38, 38, 38),     // --bg-2 / normal border (active = 20% hover)
        Color.FromArgb(29, 29, 29),     // --bg-3 / light border (hover = 10% hover)
        accent,
        Color.FromArgb(238, 238, 238),  // --text-1
        Color.FromArgb(174, 174, 174),  // --text-3
        Color.FromArgb(38, 38, 38),     // --bg-2
        Color.FromArgb(128, 128, 128),  // --text-4
        Color.FromArgb(48, 48, 48),     // --bg-1
        Color.FromArgb(111, 111, 111)); // --hover base (used by the particle layer)

    public static readonly ThemeDef[] All;

    static Theme()
    {
        All = new[]
        {
            System24("Чёрная", Color.FromArgb(181, 137, 214)),   // --purple-2
            System24("Синяя", Color.FromArgb(53, 175, 201)),     // --blue-2
            System24("Зелёная", Color.FromArgb(59, 182, 147)),   // --green-2
            System24("Красная", Color.FromArgb(223, 122, 155)),  // --red-2
            new ThemeDef("Светлая",
                Color.FromArgb(245, 245, 248), Color.FromArgb(40, 40, 46), Color.FromArgb(190, 190, 198),
                Color.FromArgb(120, 60, 230), Color.FromArgb(22, 22, 28), Color.FromArgb(88, 88, 100),
                Color.FromArgb(206, 206, 214), Color.FromArgb(92, 92, 104), Color.FromArgb(226, 226, 234),
                Color.FromArgb(40, 40, 52))
        };
        Current = All[0];
    }

    public static ThemeDef Current { get; private set; }

    public static void Apply(string? name) =>
        Current = All.FirstOrDefault(t => t.Name == name) ?? All[0];

    public static Color Bg => Current.Bg;
    public static Color Border => Current.Border;
    public static Color BorderSoft => Current.BorderSoft;
    public static Color Accent => Current.Accent;
    public static Color Text => Current.Text;
    public static Color Dim => Current.Dim;
    public static Color Track => Current.Track;
    public static Color Fill => Current.Fill;
    public static Color SelFill => Current.SelFill;
    public static Color Line => Current.Line;
    public static bool IsLight => Current.Bg.GetBrightness() > 0.5f;
}

/// <summary>Dots joined by lines that scatter away from the mouse. Used only by the background render thread.</summary>
public sealed class ParticleField
{
    private sealed class Dot { public float X, Y, VX, VY, BX, BY; }

    private const float LinkDistance = 130f;
    private const float RepelRadius = 130f;

    private readonly List<Dot> dots = new();
    private readonly List<(int A, int B, int Alpha)> links = new();
    private readonly Random rnd = new();
    private float width = 940, height = 700;

    public void Resize(int w, int h)
    {
        if (w <= 0 || h <= 0) return;
        width = w; height = h;
        int target = Mth.Clamp(w * h / 4500, 70, 180);
        while (dots.Count < target)
        {
            float angle = (float)(rnd.NextDouble() * Math.PI * 2);
            float speed = 0.3f + (float)rnd.NextDouble() * 0.5f;
            float bx = (float)Math.Cos(angle) * speed, by = (float)Math.Sin(angle) * speed;
            dots.Add(new Dot { X = (float)rnd.NextDouble() * w, Y = (float)rnd.NextDouble() * h, VX = bx, VY = by, BX = bx, BY = by });
        }
        if (dots.Count > target) dots.RemoveRange(target, dots.Count - target);
        foreach (var d in dots)
        {
            if (d.X > w) d.X = w;
            if (d.Y > h) d.Y = h;
        }
    }

    /// <summary>The window moved on the desktop: the dots resist (get kicked the opposite way) and slosh around.</summary>
    public void Shake(float windowDx, float windowDy)
    {
        const float kick = 0.3f;
        foreach (var d in dots)
        {
            d.VX -= windowDx * kick * (0.7f + 0.6f * (d.BX > 0 ? 1f : 0.8f));
            d.VY -= windowDy * kick * (0.7f + 0.6f * (d.BY > 0 ? 1f : 0.8f));
        }
    }

    public void Step(PointF mouse, float dt)
    {
        // dt = elapsed time in 60 fps frames, so the speed does not depend on the frame rate.
        dt = Mth.Clamp(dt, 0.25f, 3f);
        float relax = 1f - (float)Math.Pow(1f - 0.03f, dt);
        foreach (var d in dots)
        {
            float dx = d.X - mouse.X, dy = d.Y - mouse.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist < RepelRadius)
            {
                if (dist < 1f) { dx = 1f; dy = 0f; dist = 1f; }
                float k = 1f - dist / RepelRadius;
                float push = k * k * 1.5f;
                d.VX += dx / dist * push * dt;
                d.VY += dy / dist * push * dt;
            }

            // Relax back to the slow drift, cap the speed.
            d.VX += (d.BX - d.VX) * relax;
            d.VY += (d.BY - d.VY) * relax;
            float speed = (float)Math.Sqrt(d.VX * d.VX + d.VY * d.VY);
            if (speed > 9f) { d.VX *= 9f / speed; d.VY *= 9f / speed; }

            d.X += d.VX * dt; d.Y += d.VY * dt;
            if (d.X < 0) { d.X = 0; d.VX = Math.Abs(d.VX); d.BX = Math.Abs(d.BX); }
            else if (d.X > width) { d.X = width; d.VX = -Math.Abs(d.VX); d.BX = -Math.Abs(d.BX); }
            if (d.Y < 0) { d.Y = 0; d.VY = Math.Abs(d.VY); d.BY = Math.Abs(d.BY); }
            else if (d.Y > height) { d.Y = height; d.VY = -Math.Abs(d.VY); d.BY = -Math.Abs(d.BY); }
        }

        links.Clear();
        for (int i = 0; i < dots.Count; i++)
            for (int j = i + 1; j < dots.Count; j++)
            {
                float dx = dots[i].X - dots[j].X, dy = dots[i].Y - dots[j].Y;
                float d2 = dx * dx + dy * dy;
                if (d2 < LinkDistance * LinkDistance)
                {
                    float t = 1f - (float)Math.Sqrt(d2) / LinkDistance;
                    links.Add((i, j, (int)(62 * t) + 4));
                }
            }
    }

    /// <summary>Draws onto a transparent surface: faint lines and small dots.</summary>
    public void Draw(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color c = Theme.Line;

        using var pen = new Pen(c, 1f);
        foreach (var (a, b, alpha) in links)
        {
            pen.Color = Color.FromArgb(alpha, c);
            g.DrawLine(pen, dots[a].X, dots[a].Y, dots[b].X, dots[b].Y);
        }

        using var brush = new SolidBrush(Color.FromArgb(150, c));
        foreach (var d in dots)
            g.FillEllipse(brush, d.X - 1.7f, d.Y - 1.7f, 3.4f, 3.4f);
    }

    /// <summary>Background of the main window: plain solid colour (the animation lives in its own layer).</summary>
    public static void PaintBackground(Control c, Graphics g) => g.Clear(Theme.Bg);
}
