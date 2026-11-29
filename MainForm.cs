using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairDot;

public sealed class MainForm : Form
{
    private const string AppName = "Dertihair";
    private const int MaxCustomColors = 9;
    private const int TitleHeight = 52;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    [DllImport("user32.dll")]
    private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    private static void ForceForeground(IntPtr handle)
    {
        // Windows blocks a plain SetForegroundWindow from a background process; a short Alt tap unlocks it.
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        SetForegroundWindow(handle);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
    }

    private readonly ReticlePreset[] presets =
    {
        new("Точка", ReticleStyle.Dot, 6, 2, 0),
        new("Кольцо", ReticleStyle.Ring, 18, 2, 0),
        new("Классический крест", ReticleStyle.Cross, 10, 2, 4),
        new("Крест с точкой", ReticleStyle.CrossDot, 9, 2, 5),
        new("Квадрат", ReticleStyle.Square, 14, 2, 0),
        new("Ромб", ReticleStyle.Diamond, 14, 2, 0),
        new("Т-образный", ReticleStyle.TShape, 9, 2, 4),
        new("Четыре штриха", ReticleStyle.Ticks, 12, 2, 4),
        new("Орбита", ReticleStyle.CircleCross, 16, 2, 0)
    };

    private sealed record CatalogItem(string Category, ReticlePreset Preset);

    private static readonly CatalogItem[] Catalog =
    {
        new("Точки", new ReticlePreset("Мини-точка", ReticleStyle.Dot, 4, 2, 0)),
        new("Точки", new ReticlePreset("Точка", ReticleStyle.Dot, 6, 2, 0)),
        new("Точки", new ReticlePreset("Крупная точка", ReticleStyle.Dot, 10, 3, 0)),
        new("Точки", new ReticlePreset("Тонкая точка", ReticleStyle.Dot, 8, 1, 0)),
        new("Кольца", new ReticlePreset("Малое кольцо", ReticleStyle.Ring, 10, 2, 0)),
        new("Кольца", new ReticlePreset("Кольцо", ReticleStyle.Ring, 18, 2, 0)),
        new("Кольца", new ReticlePreset("Толстое кольцо", ReticleStyle.Ring, 20, 4, 0)),
        new("Кольца", new ReticlePreset("Тонкое кольцо", ReticleStyle.Ring, 22, 1, 0)),
        new("Кольца", new ReticlePreset("Широкое кольцо", ReticleStyle.Ring, 26, 3, 0)),
        new("Кресты", new ReticlePreset("Короткий крест", ReticleStyle.Cross, 8, 2, 3)),
        new("Кресты", new ReticlePreset("Классический крест", ReticleStyle.Cross, 10, 2, 4)),
        new("Кресты", new ReticlePreset("Длинный крест", ReticleStyle.Cross, 16, 2, 6)),
        new("Кресты", new ReticlePreset("Тонкий крест", ReticleStyle.Cross, 14, 1, 5)),
        new("Кресты", new ReticlePreset("Толстый крест", ReticleStyle.Cross, 14, 4, 5)),
        new("Кресты", new ReticlePreset("Крест с точкой", ReticleStyle.CrossDot, 9, 2, 5)),
        new("Кресты", new ReticlePreset("Точный крест", ReticleStyle.CrossDot, 14, 1, 7)),
        new("Кресты", new ReticlePreset("Штрихи", ReticleStyle.Ticks, 12, 2, 4)),
        new("Кресты", new ReticlePreset("Длинные штрихи", ReticleStyle.Ticks, 18, 2, 6)),
        new("Фигуры", new ReticlePreset("Квадрат", ReticleStyle.Square, 14, 2, 0)),
        new("Фигуры", new ReticlePreset("Большой квадрат", ReticleStyle.Square, 22, 3, 0)),
        new("Фигуры", new ReticlePreset("Ромб", ReticleStyle.Diamond, 14, 2, 0)),
        new("Фигуры", new ReticlePreset("Большой ромб", ReticleStyle.Diamond, 22, 3, 0)),
        new("Фигуры", new ReticlePreset("Т-образный", ReticleStyle.TShape, 9, 2, 4)),
        new("Фигуры", new ReticlePreset("Широкий Т", ReticleStyle.TShape, 14, 3, 6)),
        new("Комбинированные", new ReticlePreset("Орбита", ReticleStyle.CircleCross, 16, 2, 0)),
        new("Комбинированные", new ReticlePreset("Большая орбита", ReticleStyle.CircleCross, 24, 2, 0)),
        new("Комбинированные", new ReticlePreset("Кольцо + точка", ReticleStyle.CrossDot, 18, 2, 0)),
        new("Комбинированные", new ReticlePreset("Прицел FPS", ReticleStyle.CrossDot, 12, 2, 6)),
        new("Комбинированные", new ReticlePreset("Снайперский", ReticleStyle.Cross, 24, 1, 12)),
        new("Комбинированные", new ReticlePreset("Минимализм", ReticleStyle.Dot, 3, 1, 0)),
        new("Комбинированные", new ReticlePreset("X-крест", ReticleStyle.XCross, 12, 2, 3)),
        new("Комбинированные", new ReticlePreset("Большой X", ReticleStyle.XCross, 20, 2, 5)),
        new("Комбинированные", new ReticlePreset("Тонкий X", ReticleStyle.XCross, 16, 1, 4)),
        new("Комбинированные", new ReticlePreset("Y-прицел", ReticleStyle.YShape, 14, 2, 3)),
        new("Комбинированные", new ReticlePreset("Большой Y", ReticleStyle.YShape, 22, 2, 5)),
        new("Точки", new ReticlePreset("Точка 5", ReticleStyle.Dot, 5, 2, 0)),
        new("Точки", new ReticlePreset("Точка 12", ReticleStyle.Dot, 12, 3, 0)),
        new("Кольца", new ReticlePreset("Кольцо 14", ReticleStyle.Ring, 14, 2, 0)),
        new("Кольца", new ReticlePreset("Кольцо 30", ReticleStyle.Ring, 30, 2, 0)),
        new("Кресты", new ReticlePreset("Крест 12", ReticleStyle.Cross, 12, 2, 5)),
        new("Кресты", new ReticlePreset("Крест 20", ReticleStyle.Cross, 20, 3, 7)),
        new("Кресты", new ReticlePreset("Крест без разрыва", ReticleStyle.Cross, 14, 2, 0)),
        new("Фигуры", new ReticlePreset("Квадрат 18", ReticleStyle.Square, 18, 2, 0)),
        new("Фигуры", new ReticlePreset("Ромб 18", ReticleStyle.Diamond, 18, 2, 0)),
        new("Фигуры", new ReticlePreset("Штрихи 20", ReticleStyle.Ticks, 20, 2, 5)),
        new("Комбинированные", new ReticlePreset("X + точка", ReticleStyle.XCross, 14, 2, 4))
    };

    private readonly Color[] palette =
    {
        Color.White, Color.Black, Color.FromArgb(0, 255, 190),
        Color.FromArgb(255, 55, 190), Color.FromArgb(255, 75, 75),
        Color.FromArgb(255, 220, 55), Color.FromArgb(125, 255, 70),
        Color.FromArgb(85, 155, 255), Color.FromArgb(180, 110, 255)
    };

    private readonly UserSettings settings = new();
    private readonly DotOverlay overlay = new();
    private readonly ParticleOverlay particles = new();
    private bool windowDragging;
    private Point dragStartCursor, dragStartWindow;
    private readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer activationTimer = new() { Interval = 140 };
    private readonly System.Windows.Forms.Timer indicatorTimer = new() { Interval = 10 };
    private readonly TabIndicator tabIndicator = new();
    private int indicatorStartTick;
    private float indicatorFrom, indicatorTo;
    private int currentPage = -1;
    private DiscordRpc? rpc;

    private readonly PreviewControl preview = new();
    private readonly PreviewControl editorPreview = new();
    private readonly FlatLabel selectedName = new();
    private readonly FlatLabel sizeValue = new();
    private readonly FlatLabel thicknessValue = new();
    private readonly FlatLabel gapValue = new();
    private readonly FlatLabel opacityValue = new();
    private readonly FlatLabel scaleValue = new();
    private readonly FlatLabel editorState = new();
    private readonly TransFlow presetPanel = new();
    private readonly TransFlow favoritesStrip = new();
    private readonly TransFlow colorPanel = new();
    private readonly GlassSlider sizeSlider = new();
    private readonly GlassSlider thicknessSlider = new();
    private readonly GlassSlider gapSlider = new();
    private readonly GlassSlider opacitySlider = new();
    private readonly GlassSlider scaleSlider = new();
    private readonly PixelGrid pixelGrid = new();
    private readonly PresetTile[] presetButtons = new PresetTile[9];
    private readonly List<ColorSwatch> colorButtons = new();
    private readonly List<HoverButton> themeButtons = new();
    private readonly TransPanel[] pages = new TransPanel[4];
    private readonly TabButton[] tabs = new TabButton[4];
    private readonly ClipPanel catalogViewport = new();
    private TransFlow catalogPanel = new();
    private readonly CatalogScrollBar catalogScroll = new();
    private readonly Dictionary<string, TransFlow> catalogPanels = new();
    private readonly Dictionary<string, List<PresetTile>> catalogTilesByCategory = new();
    private readonly List<HoverButton> categoryButtons = new();
    private readonly TransFlow profilePanel = new();
    private readonly MotionBlurOverlay scrollBlur = new();
    private readonly System.Windows.Forms.Timer scrollBlurTimer = new() { Interval = 16 };
    private Bitmap? scrollBlurShot;
    private int scrollBlurStart, scrollBlurBaseShift;
    private string catalogCategory = "Все";

    private NotifyIcon? tray;
    private Icon? appIcon;
    private bool startHidden;
    private bool exiting;
    private bool balloonShown;
    private bool chromeApplied;
    private int selectedPreset;
    private string? catalogSelectedName;

    private string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Dertihair", "settings.ini");

    public MainForm(bool startHidden)
    {
        this.startHidden = startHidden;

        LoadSettings();
        Theme.Apply(settings.ThemeName);

        rpc = new DiscordRpc(settings.DiscordAppId, settings.DiscordRpcEnabled);
        rpc.Start();

        try
        {
            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch { }
        appIcon ??= SystemIcons.Application;
        Icon = appIcon;

        BuildInterface();
        ApplySettingsToOverlay();
        overlay.Show();
        SetupTray();

        saveTimer.Tick += (_, _) => { saveTimer.Stop(); SaveSettings(); };
        VisibleChanged += (_, _) => UpdateAnimation();
        SizeChanged += (_, _) => UpdateAnimation();

        Shown += (_, _) =>
        {
            ApplyWindowChrome();
            particles.Attach(this);
            UpdateAnimation();
            ForceForeground(Handle);
            BringToFront();
            activationTimer.Tick += (_, _) =>
            {
                activationTimer.Stop();
                ForceForeground(Handle);
            };
            activationTimer.Start();
        };
        FormClosing += OnMainFormClosing;
        FormClosed += (_, _) =>
        {
            particles.Dispose();
            saveTimer.Stop();
            activationTimer.Dispose();
            indicatorTimer.Dispose();
            scrollBlurTimer.Dispose();
            scrollBlurShot?.Dispose();
            rpc?.Dispose();
            tray?.Dispose();
            overlay.Close();
            overlay.Dispose();
        };
    }

    // The animation only runs while the window is actually on screen (zero idle CPU in the tray).
    private void UpdateAnimation()
    {
        bool run = settings.AnimatedBackground && Visible && WindowState != FormWindowState.Minimized;
        particles.SetRunning(run);
    }

    private void ScheduleSave()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00020000;      // WS_MINIMIZEBOX: allows minimise from the taskbar of a borderless window
            return cp;
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    protected override void OnPaintBackground(PaintEventArgs e) => ParticleField.PaintBackground(this, e.Graphics);

    // ───────────────────────────── tray / lifetime ─────────────────────────────

    public void ShowFromTray()
    {
        startHidden = false;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        ForceForeground(Handle);
        BringToFront();
    }

    private void HideToTray()
    {
        SaveSettings();
        Hide();
        if (!balloonShown && tray != null)
        {
            balloonShown = true;
            tray.ShowBalloonTip(1500, AppName, "Работает в трее. Нажмите на значок, чтобы открыть.", ToolTipIcon.Info);
        }
    }

    private void ExitApp()
    {
        exiting = true;
        if (tray != null) tray.Visible = false;
        Close();
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!exiting && settings.CloseToTray && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        SaveSettings();
    }

    private void SetupTray()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()),
            ShowImageMargin = false,
            BackColor = Color.FromArgb(18, 18, 22),
            ForeColor = Color.FromArgb(232, 232, 236),
            Font = UiFont.Make(9f)
        };
        var open = new ToolStripMenuItem("Открыть " + AppName) { ForeColor = menu.ForeColor };
        open.Click += (_, _) => ShowFromTray();
        var exit = new ToolStripMenuItem("Выход") { ForeColor = menu.ForeColor };
        exit.Click += (_, _) => ExitApp();
        menu.Items.Add(open);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);

        tray = new NotifyIcon
        {
            Icon = appIcon,
            Text = AppName,
            Visible = true,
            ContextMenuStrip = menu
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
    }

    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        private static readonly Color Back = Color.FromArgb(18, 18, 22);
        private static readonly Color Hot = Color.FromArgb(44, 44, 54);
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => Color.FromArgb(62, 62, 69);
        public override Color MenuItemBorder => Theme.Accent;
        public override Color MenuItemSelected => Hot;
        public override Color MenuItemSelectedGradientBegin => Hot;
        public override Color MenuItemSelectedGradientEnd => Hot;
        public override Color SeparatorDark => Color.FromArgb(62, 62, 69);
        public override Color SeparatorLight => Color.FromArgb(62, 62, 69);
    }

    private static bool GetAutostart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            return key?.GetValue(AppName) is string;
        }
        catch { return false; }
    }

    private static void SetAutostart(bool enabled)
    {
        try
        {
            const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
            using var key = Registry.CurrentUser.OpenSubKey(runKey, true) ?? Registry.CurrentUser.CreateSubKey(runKey);
            if (enabled)
                key.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --tray");
            else
                key.DeleteValue(AppName, false);
        }
        catch { }
    }

    // ───────────────────────────── window chrome ─────────────────────────────

    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    private void ApplyWindowChrome()
    {
        try
        {
            int darkMode = Theme.IsLight ? 0 : 1;
            int rounded = 2;
            int border = ColorRef(Theme.IsLight ? Theme.Border : Theme.Bg);
            DwmSetWindowAttribute(Handle, 20, ref darkMode, sizeof(int));
            DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            chromeApplied = true;
        }
        catch
        {
            // Not available on older Windows versions; the UI stays usable.
        }
    }

    // Manual window dragging: the OS "move window" loop is modal and starves our animation, so we move the window ourselves.
    private void AttachDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            // Never start a window drag from a tab or caption button — that steals their clicks.
            if (control.GetChildAtPoint(e.Location) != null) return;
            windowDragging = true;
            dragStartCursor = Cursor.Position;
            dragStartWindow = Location;
            control.Capture = true;
        };
        control.MouseMove += (_, _) =>
        {
            if (!windowDragging) return;
            Point p = Cursor.Position;
            Location = new Point(dragStartWindow.X + p.X - dragStartCursor.X, dragStartWindow.Y + p.Y - dragStartCursor.Y);
        };
        control.MouseUp += (_, _) =>
        {
            if (!windowDragging) return;
            windowDragging = false;
            control.Capture = false;
        };
    }

    // ───────────────────────────── UI construction ─────────────────────────────

    private static FlatLabel MakeLabel(string text, int x, int y, float size = 9f, bool bold = false, bool dim = true)
    {
        return new FlatLabel
        {
            Dim = dim,
            Font = UiFont.Make(size, bold),
            Text = text,
            Location = new Point(x, y)
        };
    }

    private void BuildInterface()
    {
        Text = AppName;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = true;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(940, 700);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = UiFont.Make(9f);
        DoubleBuffered = true;

        // Title bar: logo, name, tabs, window buttons.
        var titleBar = new TransPanel { Location = new Point(0, 0), Size = new Size(940, TitleHeight) };
        titleBar.Paint += (_, e) =>
        {
            using var line = new Pen(Theme.BorderSoft, 1f);
            e.Graphics.DrawLine(line, 0, titleBar.Height - 1, titleBar.Width, titleBar.Height - 1);
        };
        AttachDrag(titleBar);

        var logo = new LogoControl { Location = new Point(18, 10), Size = new Size(32, 32) };
        AttachDrag(logo);
        var name = MakeLabel("DERTIHAIR", 58, 13, 13f, true, false);
        AttachDrag(name);
        titleBar.Controls.Add(logo);
        titleBar.Controls.Add(name);

        string[] tabNames = { "ПРИЦЕЛ", "РЕДАКТОР", "КАТАЛОГ", "НАСТРОЙКИ" };
        for (int i = 0; i < tabNames.Length; i++)
        {
            int index = i;
            tabs[i] = new TabButton { Text = tabNames[i], Location = new Point(220 + i * 112, 0), Size = new Size(110, TitleHeight) };
            tabs[i].Click += (_, _) => ShowPage(index);
            titleBar.Controls.Add(tabs[i]);
        }

        var minimize = new CaptionButton { Location = new Point(940 - 92, 0), Size = new Size(46, TitleHeight) };
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        var close = new CaptionButton { IsClose = true, Location = new Point(940 - 46, 0), Size = new Size(46, TitleHeight) };
        close.Click += (_, _) => Close();
        titleBar.Controls.Add(minimize);
        titleBar.Controls.Add(close);

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = new TransPanel
            {
                Location = new Point(0, TitleHeight),
                Size = new Size(940, 700 - TitleHeight)
            };
            Controls.Add(pages[i]);
        }
        Controls.Add(titleBar);

        // Pages switch instantly; only the accent underline glides smoothly between tabs.
        for (int i = 1; i < pages.Length; i++) pages[i].Visible = false;

        tabIndicator.Size = new Size(60, 3);
        tabIndicator.Location = new Point(tabs[0].Left + tabs[0].Width / 2 - 30, TitleHeight - 4);
        titleBar.Controls.Add(tabIndicator);
        tabIndicator.BringToFront();

        indicatorTimer.Tick += (_, _) =>
        {
            float p = Mth.Clamp((Environment.TickCount - indicatorStartTick) / 140f, 0f, 1f);
            float e = p * p * (3f - 2f * p);
            tabIndicator.Location = new Point(
                (int)Math.Round(indicatorFrom + (indicatorTo - indicatorFrom) * e), TitleHeight - 4);
            if (p >= 1f) indicatorTimer.Stop();
        };

        BuildAimPage(pages[0]);
        BuildEditorPage(pages[1]);
        BuildCatalogPage(pages[2]);
        BuildSettingsPage(pages[3]);
        ShowPage(0);
    }

    private void ShowPage(int index)
    {
        if (currentPage == index) return;
        foreach (var page in pages) ResetPageAnimations(page);
        foreach (var tab in tabs) tab.ResetAnimations();

        indicatorTimer.Stop();

        currentPage = index;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].Active = i == index;
            tabs[i].Invalidate();
        }

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].Visible = i == index;
            pages[i].Location = new Point(0, TitleHeight);
        }

        indicatorFrom = tabIndicator.Location.X;
        indicatorTo = tabs[index].Left + tabs[index].Width / 2f - tabIndicator.Width / 2f;
        indicatorStartTick = Environment.TickCount;
        indicatorTimer.Stop();
        indicatorTimer.Start();
        Invalidate(true);
        UpdateRpcPresence();
    }

    private void UpdateRpcPresence()
    {
        string page = currentPage switch
        {
            0 => "Прицел",
            1 => "Редактор",
            2 => "Каталог прицелов",
            3 => "Настройки",
            _ => "Dertihair"
        };
        string reticle = !settings.IsSelected ? "Прицел не выбран"
            : settings.Style == ReticleStyle.Custom ? "Свой прицел"
            : settings.Style.ToString();
        rpc?.SetPresence("Dertihair · " + page, reticle);
    }

    /// <summary>Hidden pages keep their controls alive, so their animations must be stopped explicitly.</summary>
    private static void ResetPageAnimations(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is HoverControl hover) hover.ResetAnimations();
            else if (c is PresetTile tile) tile.ResetAnimations();
            ResetPageAnimations(c);
        }
    }

    private static GlassPanel MakeCard(int x, int y, int w, int h) =>
        new() { Location = new Point(x, y), Size = new Size(w, h), CornerRadius = 0 };

    private static FlatLabel SectionTitle(string text, int x, int y)
    {
        var label = MakeLabel(text, x, y, 9f, true, false);
        label.Bar = true;
        return label;
    }

    private HoverButton MakeButton(string text, Point location, Size size) =>
        new() { Text = text, Location = location, Size = size, Font = UiFont.Make(9f) };

    // ── Page 1: reticle ──

    private void BuildAimPage(Control page)
    {
        var left = MakeCard(16, 8, 290, 632);
        page.Controls.Add(left);

        left.Controls.Add(SectionTitle("ПРЕДПРОСМОТР", 18, 17));
        preview.Location = new Point(18, 50);
        preview.Size = new Size(254, 190);
        preview.Settings = settings;
        left.Controls.Add(preview);

        selectedName.AutoSizeToText = false;
        selectedName.Dim = false;
        selectedName.Location = new Point(18, 248);
        selectedName.Size = new Size(254, 26);
        selectedName.TextAlign = ContentAlignment.MiddleCenter;
        selectedName.Font = UiFont.Make(10f, true);
        left.Controls.Add(selectedName);

        left.Controls.Add(SectionTitle("ЦВЕТ", 18, 292));
        colorPanel.Location = new Point(14, 320);
        colorPanel.Size = new Size(266, 168);
        colorPanel.WrapContents = true;
        left.Controls.Add(colorPanel);
        RebuildColorSwatches();

        left.Controls.Add(MakeLabel("«+» — добавить свой цвет", 18, 496, 8.5f));
        left.Controls.Add(MakeLabel("Правая кнопка по своему цвету — удалить", 18, 517, 8.5f));
        left.Controls.Add(MakeLabel("Настройки применяются сразу", 18, 594, 8.5f));

        var right = MakeCard(322, 8, 602, 632);
        page.Controls.Add(right);

        right.Controls.Add(SectionTitle("ВЫБОР ПРИЦЕЛА", 20, 17));
        right.Controls.Add(MakeLabel("Выберите форму. Размер, толщина и разрыв запоминаются для каждого прицела.", 20, 43));

        presetPanel.Location = new Point(14, 72);
        presetPanel.Size = new Size(580, 190);
        presetPanel.WrapContents = true;
        presetPanel.AutoScroll = false;
        right.Controls.Add(presetPanel);

        for (int i = 0; i < presets.Length; i++)
        {
            int index = i;
            var tile = new PresetTile(presets[i])
            {
                Size = new Size(174, 58),
                Margin = new Padding(5, 1, 5, 1),
                AccentColor = Color.FromArgb(settings.ColorArgb)
            };
            tile.Click += (_, _) => SelectPreset(index);
            presetButtons[i] = tile;
            presetPanel.Controls.Add(tile);
        }

        right.Controls.Add(MakeLabel("ИЗБРАННОЕ:", 20, 277, 8.5f, true, false));
        favoritesStrip.Location = new Point(110, 266);
        favoritesStrip.Size = new Size(490, 44);
        favoritesStrip.WrapContents = false;
        right.Controls.Add(favoritesStrip);
        RebuildFavoritesStrip();

        var toCatalog = MakeButton("Открыть каталог прицелов →", new Point(14, 316), new Size(580, 30));
        toCatalog.Click += (_, _) => ShowPage(2);
        right.Controls.Add(toCatalog);

        right.Controls.Add(SectionTitle("ТОЧНАЯ НАСТРОЙКА", 20, 356));
        AddSlider(right, "Размер", sizeSlider, sizeValue, 2, 36, settings.Size, 18, 388, 268, v => settings.Size = v);
        AddSlider(right, "Разрыв", gapSlider, gapValue, 0, 24, settings.Gap, 302, 388, 268, v => settings.Gap = v);
        AddSlider(right, "Толщина", thicknessSlider, thicknessValue, 1, 8, settings.Thickness, 18, 478, 268, v => settings.Thickness = v);
        AddSlider(right, "Прозрачность", opacitySlider, opacityValue, 10, 100, settings.Opacity, 302, 478, 268, v => settings.Opacity = v);

        var reset = MakeButton("Сбросить параметры", new Point(20, 578), new Size(220, 38));
        reset.Click += (_, _) =>
        {
            settings.PerStyle.Clear();
            settings.HasSelection = true;
            settings.Style = ReticleStyle.CrossDot;
            settings.Size = 9;
            settings.Thickness = 2;
            settings.Gap = 5;
            settings.Opacity = 100;
            settings.ColorArgb = (Theme.Current.Name == "Светлая" ? Color.Black : Color.White).ToArgb();
            selectedPreset = 3;
            SyncControls();
            ApplyAll();
        };
        right.Controls.Add(reset);
        right.Controls.Add(MakeLabel("Изменения сохраняются автоматически", 302, 618, 8.5f));
    }

    private void AddSlider(Control parent, string title, GlassSlider slider, FlatLabel valueLabel,
        int min, int max, int value, int x, int y, int groupWidth, Action<int> setter)
    {
        var group = new TransPanel { Location = new Point(x, y), Size = new Size(groupWidth, 76) };

        var name = MakeLabel(title.ToUpperInvariant(), 10, 6, 8.5f, true, true);

        valueLabel.AutoSizeToText = false;
        valueLabel.Dim = false;
        valueLabel.Accent = true;
        valueLabel.Location = new Point(groupWidth - 54, 5);
        valueLabel.Size = new Size(44, 22);
        valueLabel.TextAlign = ContentAlignment.MiddleRight;

        slider.Minimum = min;
        slider.Maximum = max;
        slider.Value = Mth.Clamp(value, min, max);
        slider.Location = new Point(7, 31);
        slider.Size = new Size(groupWidth - 14, 34);
        slider.ValueChanged += (_, _) =>
        {
            setter(slider.Value);
            valueLabel.Text = title == "Прозрачность" ? slider.Value + "%" : slider.Value.ToString();
            ApplyAll();
        };

        valueLabel.Text = title == "Прозрачность" ? slider.Value + "%" : slider.Value.ToString();
        group.Controls.Add(name);
        group.Controls.Add(valueLabel);
        group.Controls.Add(slider);
        parent.Controls.Add(group);
    }

    // ── colours ──

    private void RebuildColorSwatches()
    {
        colorPanel.SuspendLayout();
        foreach (var c in colorPanel.Controls.Cast<Control>().ToList()) c.Dispose();
        colorPanel.Controls.Clear();
        colorButtons.Clear();

        foreach (var c in palette) AddSwatch(c, false);
        foreach (int argb in settings.CustomColors) AddSwatch(Color.FromArgb(argb), true);

        if (settings.CustomColors.Count < MaxCustomColors)
        {
            var add = new ColorSwatch { IsAdd = true, Size = new Size(34, 34), Margin = new Padding(5, 4, 5, 4) };
            add.Click += (_, _) => BeginInvoke(new Action(AddCustomColor));
            colorPanel.Controls.Add(add);
        }
        colorPanel.ResumeLayout();
        UpdateColorSelection();
    }

    private void AddSwatch(Color color, bool custom)
    {
        var swatch = new ColorSwatch
        {
            Size = new Size(34, 34),
            Margin = new Padding(5, 4, 5, 4),
            SwatchColor = color
        };
        swatch.MouseUp += (_, e) =>
        {
            if (!swatch.ClientRectangle.Contains(e.Location)) return;
            if (e.Button == MouseButtons.Left)
                SetColor(color);
            else if (e.Button == MouseButtons.Right && custom)
                BeginInvoke(new Action(() => RemoveCustomColor(color.ToArgb())));
        };
        colorButtons.Add(swatch);
        colorPanel.Controls.Add(swatch);
    }

    private void AddCustomColor()
    {
        using var dialog = new ColorDialog { Color = Color.FromArgb(settings.ColorArgb), FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        int argb = Color.FromArgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToArgb();
        bool known = palette.Any(p => p.ToArgb() == argb) || settings.CustomColors.Contains(argb);
        if (!known && settings.CustomColors.Count < MaxCustomColors)
            settings.CustomColors.Add(argb);

        RebuildColorSwatches();
        SetColor(Color.FromArgb(argb));
    }

    private void RemoveCustomColor(int argb)
    {
        settings.CustomColors.Remove(argb);
        RebuildColorSwatches();
        SaveSettings();
    }

    private void SetColor(Color color)
    {
        settings.ColorArgb = color.ToArgb();
        ApplyAll();
    }

    private void UpdateColorSelection()
    {
        int current = settings.ColorArgb;
        foreach (var swatch in colorButtons)
        {
            swatch.Selected = swatch.SwatchColor.ToArgb() == current;
            swatch.Invalidate();
        }
    }

    // ── Page 2: reticle editor ──

    private void BuildEditorPage(Control page)
    {
        var left = MakeCard(16, 8, 470, 632);
        page.Controls.Add(left);
        left.Controls.Add(SectionTitle("ХОЛСТ  21 × 21", 20, 17));

        pixelGrid.Location = new Point(24, 52);
        pixelGrid.Size = new Size(420, 420);
        pixelGrid.Load(settings.CustomGrid);
        pixelGrid.CellsChanged += (_, _) => OnGridChanged();
        left.Controls.Add(pixelGrid);

        left.Controls.Add(MakeLabel("Левая кнопка — рисовать,  правая — стирать", 24, 483, 8.5f));

        var clear = MakeButton("Очистить", new Point(24, 520), new Size(130, 38));
        clear.Click += (_, _) => LoadGridAndApply(new string('0', ReticleRenderer.GridN * ReticleRenderer.GridN));
        var cross = MakeButton("Шаблон: крест", new Point(166, 520), new Size(130, 38));
        cross.Click += (_, _) => LoadGridAndApply(ReticleRenderer.DefaultGrid());
        var dot = MakeButton("Шаблон: точка", new Point(308, 520), new Size(130, 38));
        dot.Click += (_, _) =>
        {
            int n = ReticleRenderer.GridN, c = n / 2;
            var chars = new string('0', n * n).ToCharArray();
            for (int y = c - 1; y <= c + 1; y++)
                for (int x = c - 1; x <= c + 1; x++)
                    chars[y * n + x] = '1';
            LoadGridAndApply(new string(chars));
        };
        left.Controls.Add(clear);
        left.Controls.Add(cross);
        left.Controls.Add(dot);

        var right = MakeCard(502, 8, 422, 632);
        page.Controls.Add(right);
        right.Controls.Add(SectionTitle("ПРЕДПРОСМОТР", 20, 17));

        editorPreview.Location = new Point(20, 50);
        editorPreview.Size = new Size(382, 220);
        editorPreview.Settings = settings;
        right.Controls.Add(editorPreview);

        editorState.Dim = false;
        editorState.Font = UiFont.Make(9.5f, true);
        editorState.Location = new Point(20, 280);
        right.Controls.Add(editorState);

        AddSlider(right, "Масштаб пикселя", scaleSlider, scaleValue, 1, 8, settings.CustomScale, 18, 316, 386, v => settings.CustomScale = v);

        // Symmetry row.
        right.Controls.Add(MakeLabel("Симметрия", 20, 409, 9f, true, false));
        right.Controls.Add(MakeLabel("Рисовать зеркально по обеим осям", 20, 434, 8.5f));
        var symmetry = new ToggleSwitch { Location = new Point(422 - 20 - 46, 412) };
        symmetry.CheckedChanged += (_, _) => pixelGrid.Symmetry = symmetry.Checked;
        right.Controls.Add(symmetry);

        var use = MakeButton("Использовать свой прицел", new Point(20, 490), new Size(382, 38));
        use.Click += (_, _) =>
        {
            settings.HasSelection = true;
            settings.Style = ReticleStyle.Custom;
            selectedPreset = -1;
            ApplyAll();
        };
        right.Controls.Add(use);

        right.Controls.Add(MakeLabel("Цвет и прозрачность — на вкладке «Прицел».", 20, 545, 8.5f));
        right.Controls.Add(MakeLabel("Прицел применяется сразу при рисовании.", 20, 568, 8.5f));
    }

    private void LoadGridAndApply(string grid)
    {
        pixelGrid.Load(grid);
        OnGridChanged();
    }

    private void OnGridChanged()
    {
        settings.CustomGrid = pixelGrid.Serialize();
        settings.HasSelection = true;
        settings.Style = ReticleStyle.Custom;
        selectedPreset = -1;
        ApplyAll();
    }

    // ── Page 3: crosshair catalog ──

    private void BuildCatalogPage(Control page)
    {
        var sidebar = MakeCard(16, 8, 200, 632);
        page.Controls.Add(sidebar);
        sidebar.Controls.Add(SectionTitle("КАТЕГОРИИ", 16, 16));

        string[] categories = { "Все", "Точки", "Кольца", "Кресты", "Фигуры", "Комбинированные", "★ Избранное" };
        for (int i = 0; i < categories.Length; i++)
        {
            string category = categories[i];
            var button = MakeButton(category, new Point(16, 56 + i * 46), new Size(168, 36));
            button.Click += (_, _) => ShowCatalogCategory(category);
            sidebar.Controls.Add(button);
            categoryButtons.Add(button);
        }

        sidebar.Controls.Add(SectionTitle("ПРОФИЛИ", 16, 380));
        var saveProfile = MakeButton("+ Сохранить профиль", new Point(16, 408), new Size(168, 34));
        saveProfile.Click += (_, _) => SaveProfile();
        sidebar.Controls.Add(saveProfile);

        profilePanel.Location = new Point(16, 450);
        profilePanel.Size = new Size(168, 168);
        profilePanel.WrapContents = false;
        sidebar.Controls.Add(profilePanel);
        RebuildProfiles();

        var library = MakeCard(232, 8, 692, 632);
        page.Controls.Add(library);
        library.Controls.Add(SectionTitle("КАТАЛОГ ПРИЦЕЛОВ", 18, 16));

        catalogViewport.Location = new Point(14, 56);
        catalogViewport.Size = new Size(646, 560);
        library.Controls.Add(catalogViewport);

        catalogViewport.MouseWheel += (_, e) => catalogScroll.Value += e.Delta > 0 ? -60 : 60;

        catalogScroll.Location = new Point(668, 56);
        catalogScroll.Size = new Size(12, 560);
        catalogScroll.ValueChanged += (_, _) => catalogPanel.Location = new Point(0, -catalogScroll.Value);
        library.Controls.Add(catalogScroll);

        BuildCatalogPanels();
        ShowCatalogCategory("Все");
    }

    /// <summary>Scrolls the catalog and leaves a short translucent trail of the previous frame.</summary>
    private void DoCatalogScroll(int delta)
    {
        if (catalogScroll.MaxValue <= 0) return;
        int old = catalogScroll.Value;
        int next = Mth.Clamp(old + (delta > 0 ? -60 : 60), 0, catalogScroll.MaxValue);
        if (next == old) return;

        if (scrollBlurShot == null || scrollBlurShot.Size != catalogViewport.ClientSize)
        {
            scrollBlurShot?.Dispose();
            scrollBlurShot = new Bitmap(catalogViewport.ClientSize.Width, catalogViewport.ClientSize.Height);
        }
        catalogViewport.DrawToBitmap(scrollBlurShot, catalogViewport.ClientRectangle);

        scrollBlur.Image = scrollBlurShot;
        scrollBlurBaseShift = (next - old) / 2;
        scrollBlur.ShiftY = scrollBlurBaseShift;
        scrollBlur.Alpha = 42;
        scrollBlur.Visible = true;

        catalogScroll.Value = next;
        scrollBlurStart = Environment.TickCount;
        scrollBlurTimer.Stop();
        scrollBlurTimer.Start();
    }

    private void SyncCatalogScroll()
    {
        catalogScroll.Maximum = Math.Max(1, catalogPanel.Height);
        catalogScroll.Viewport = catalogViewport.ClientSize.Height;
        catalogScroll.Value = -catalogPanel.Location.Y;
    }

    private void SaveProfile()
    {
        var profile = new ReticleProfile
        {
            Name = "Профиль " + (settings.Profiles.Count + 1),
            Style = settings.Style,
            Size = settings.Size,
            Thickness = settings.Thickness,
            Gap = settings.Gap,
            Opacity = settings.Opacity,
            ColorArgb = settings.ColorArgb,
            CustomScale = settings.CustomScale,
            CustomGrid = settings.CustomGrid
        };
        settings.Profiles.Add(profile);
        SaveSettings();
        RebuildProfiles();
    }

    private void ApplyProfile(ReticleProfile profile)
    {
        settings.Style = profile.Style;
        settings.Size = Mth.Clamp(profile.Size, 2, 36);
        settings.Thickness = Mth.Clamp(profile.Thickness, 1, 8);
        settings.Gap = Mth.Clamp(profile.Gap, 0, 24);
        settings.Opacity = Mth.Clamp(profile.Opacity, 10, 100);
        settings.ColorArgb = profile.ColorArgb;
        settings.CustomScale = Mth.Clamp(profile.CustomScale, 1, 8);
        if (profile.CustomGrid.Length == ReticleRenderer.GridN * ReticleRenderer.GridN)
            settings.CustomGrid = profile.CustomGrid;
        settings.HasSelection = true;
        selectedPreset = -1;
        catalogSelectedName = profile.Name;
        pixelGrid.Load(settings.CustomGrid);
        SyncControls();
        ApplyAll();
        SaveSettings();
    }

    private void RebuildProfiles()
    {
        foreach (var c in profilePanel.Controls.Cast<Control>().ToList()) c.Dispose();
        profilePanel.Controls.Clear();
        foreach (var profile in settings.Profiles)
        {
            var button = MakeButton(profile.Name, Point.Empty, new Size(168, 30));
            button.Click += (_, _) => ApplyProfile(profile);
            button.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                settings.Profiles.Remove(profile);
                SaveSettings();
                RebuildProfiles();
            };
            profilePanel.Controls.Add(button);
        }
    }

    // Every category has its own ready-made panel: switching is just Visible = true/false.
    private void BuildCatalogPanels()
    {
        var categories = new List<string> { "Все" };
        categories.AddRange(Catalog.Select(x => x.Category).Distinct());
        categories.Add("★ Избранное");

        foreach (string category in categories.Distinct())
        {
            IEnumerable<CatalogItem> items = category == "Все" ? Catalog
                : category == "★ Избранное" ? Catalog.Where(x => settings.Favorites.Contains(x.Preset.Name))
                : Catalog.Where(x => x.Category == category);

            var panel = CreateCatalogPanel(items, out var tiles);
            catalogPanels[category] = panel;
            catalogTilesByCategory[category] = tiles;
        }
    }

    private TransFlow CreateCatalogPanel(IEnumerable<CatalogItem> items, out List<PresetTile> tiles)
    {
        var panel = new TransFlow
        {
            Location = Point.Empty,
            Size = new Size(646, 560),
            WrapContents = true,
            AutoScroll = false,
            Visible = false
        };
        tiles = new List<PresetTile>();
        foreach (var item in items)
        {
            var tile = CreateCatalogTile(item);
            panel.Controls.Add(tile);
            tiles.Add(tile);
        }
        int columns = Math.Max(1, (panel.ClientSize.Width - 12) / 156);
        int rows = (int)Math.Ceiling(tiles.Count / (float)columns);
        panel.Height = Math.Max(catalogViewport.ClientSize.Height, rows * 76 + 12);
        panel.MouseWheel += (_, e) => catalogScroll.Value += e.Delta > 0 ? -60 : 60;
        catalogViewport.Controls.Add(panel);
        return panel;
    }

    private PresetTile CreateCatalogTile(CatalogItem item)
    {
        var tile = new PresetTile(item.Preset)
        {
            Size = new Size(150, 64),
            Margin = new Padding(6),
            Tag = item.Category,
            AccentColor = Color.FromArgb(settings.ColorArgb),
            Favorite = settings.Favorites.Contains(item.Preset.Name)
        };
        tile.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ApplyCatalogItem(item.Preset, tile);
            else if (e.Button == MouseButtons.Right) ToggleFavorite(item.Preset.Name);
        };
        return tile;
    }

    private void ToggleFavorite(string name)
    {
        if (!settings.Favorites.Remove(name)) settings.Favorites.Add(name);
        foreach (var list in catalogTilesByCategory.Values)
            foreach (var tile in list)
                tile.Favorite = settings.Favorites.Contains(tile.Preset.Name);

        RebuildFavoritesPanel();
        RebuildFavoritesStrip();
        SaveSettings();
        catalogViewport.Invalidate(true);
    }

    /// <summary>Favourite crosshairs are pinned right on the first tab, under the preset grid.</summary>
    private void RebuildFavoritesStrip()
    {
        foreach (var c in favoritesStrip.Controls.Cast<Control>().ToList()) c.Dispose();
        favoritesStrip.Controls.Clear();
        foreach (string name in settings.Favorites)
        {
            var item = Catalog.FirstOrDefault(x => x.Preset.Name == name);
            if (item == null) continue;
            var button = MakeButton(name, Point.Empty, new Size(128, 32));
            button.Click += (_, _) => ApplyCatalogItem(item.Preset, null);
            favoritesStrip.Controls.Add(button);
        }
    }

    private void RebuildFavoritesPanel()
    {
        if (catalogPanels.TryGetValue("★ Избранное", out var old))
        {
            catalogViewport.Controls.Remove(old);
            old.Dispose();
            catalogPanels.Remove("★ Избранное");
            catalogTilesByCategory.Remove("★ Избранное");
        }

        var panel = CreateCatalogPanel(Catalog.Where(x => settings.Favorites.Contains(x.Preset.Name)), out var tiles);
        catalogPanels["★ Избранное"] = panel;
        catalogTilesByCategory["★ Избранное"] = tiles;
        if (catalogCategory == "★ Избранное")
        {
            catalogPanel = panel;
            panel.Visible = true;
        }
    }

    private void ShowCatalogCategory(string category)
    {
        catalogCategory = category;
        foreach (var kv in catalogPanels) kv.Value.Visible = kv.Key == category;
        catalogPanel = catalogPanels[category];
        foreach (var button in categoryButtons)
        {
            button.ResetAnimations();
            button.Selected = button.Text == category;
            button.Invalidate();
        }
        catalogScroll.Value = 0;
        catalogPanel.Location = Point.Empty;
        SyncCatalogScroll();
    }

    private void ApplyCatalogItem(ReticlePreset preset, PresetTile? tile)
    {
        settings.HasSelection = true;
        settings.Style = preset.Style;
        if (settings.PerPreset.TryGetValue(preset.Name, out var saved))
        {
            settings.Size = Mth.Clamp(saved.Size, 2, 36);
            settings.Thickness = Mth.Clamp(saved.Thickness, 1, 8);
            settings.Gap = Mth.Clamp(saved.Gap, 0, 24);
        }
        else
        {
            settings.Size = preset.Size;
            settings.Thickness = preset.Thickness;
            settings.Gap = preset.Gap;
        }
        selectedPreset = -1;
        catalogSelectedName = preset.Name;

        foreach (var list in catalogTilesByCategory.Values)
            foreach (var t in list) t.Selected = ReferenceEquals(t, tile);

        SyncControls();
        ApplyAll();
        ShowPage(0);
    }

    // ── Page 4: settings ──

    private void BuildSettingsPage(Control page)
    {
        var general = MakeCard(16, 8, 440, 300);
        page.Controls.Add(general);
        general.Controls.Add(SectionTitle("ОБЩИЕ", 20, 17));

        AddToggleRow(general, "Автозагрузка", "Запускать вместе с Windows, сразу в трее", 56, 440, GetAutostart(), SetAutostart);
        AddToggleRow(general, "Сворачивать в трей", "При закрытии окно прячется в трей, а не выходит", 120, 440, settings.CloseToTray, v =>
        {
            settings.CloseToTray = v;
            SaveSettings();
        });
        AddToggleRow(general, "Анимированный фон", "Точки и линии на фоне. Выключите, если нужен максимум FPS", 184, 440, settings.AnimatedBackground, v =>
        {
            settings.AnimatedBackground = v;
            UpdateAnimation();
            SaveSettings();
        });
        general.Controls.Add(MakeLabel("Выйти из программы можно через значок в трее → «Выход».", 20, 261, 8.5f));

        var themes = MakeCard(472, 8, 452, 300);
        page.Controls.Add(themes);
        themes.Controls.Add(SectionTitle("ТЕМА", 20, 17));

        for (int i = 0; i < Theme.All.Length; i++)
        {
            var def = Theme.All[i];
            var chip = new HoverButton
            {
                Text = def.Name,
                DotColor = def.Accent,
                Selected = def.Name == Theme.Current.Name,
                Location = new Point(20 + (i % 2) * 208, 60 + (i / 2) * 56),
                Size = new Size(196, 44),
                Font = UiFont.Make(9.5f)
            };
            string themeName = def.Name;
            chip.Click += (_, _) => ApplyTheme(themeName);
            themeButtons.Add(chip);
            themes.Controls.Add(chip);
        }
        themes.Controls.Add(MakeLabel("Тема меняет цвета интерфейса и фона.", 20, 236, 8.5f));

        var games = MakeCard(16, 324, 908, 190);
        page.Controls.Add(games);
        games.Controls.Add(SectionTitle("ИГРЫ И ПОЛНЫЙ ЭКРАН", 20, 17));
        games.Controls.Add(MakeLabel("Прицел виден в режиме «Полноэкранный оконный» (Fullscreen Windowed / Borderless).", 20, 52, 9f, false, false));
        games.Controls.Add(MakeLabel("Counter-Strike 2:  Настройки → Видео → Режим экрана → «Полноэкранный оконный».", 20, 83, 8.5f));
        games.Controls.Add(MakeLabel("Fortnite:  Настройки → Видео → Режим окна → «Оконный полноэкранный» (Windowed Fullscreen).", 20, 108, 8.5f));
        games.Controls.Add(MakeLabel("В настоящем эксклюзивном полноэкранном режиме Windows не показывает чужие окна поверх игры.", 20, 141, 8.5f));
        games.Controls.Add(MakeLabel("Это ограничение системы: обойти его можно только внедрением в игру, а это риск бана.", 20, 162, 8.5f));

        var rpcCard = MakeCard(16, 524, 908, 108);
        page.Controls.Add(rpcCard);
        rpcCard.Controls.Add(SectionTitle("DISCORD RPC", 20, 12));
        rpcCard.Controls.Add(MakeLabel("ID приложения (18 цифр):", 20, 44, 8.5f));
        var idBox = new TextBox
        {
            Text = settings.DiscordAppId,
            Location = new Point(20, 66),
            Size = new Size(320, 24),
            Font = UiFont.Make(9f),
            BackColor = Theme.SelFill,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };
        idBox.TextChanged += (_, _) =>
        {
            settings.DiscordAppId = idBox.Text;
            rpc?.SetConfig(settings.DiscordAppId, settings.DiscordRpcEnabled);
            SaveSettings();
        };
        rpcCard.Controls.Add(idBox);

        rpcCard.Controls.Add(MakeLabel("Показывать в Discord", 380, 48, 9f, true, false));
        rpcCard.Controls.Add(MakeLabel("Вкладка и выбранный прицел", 380, 70, 8.5f));
        var rpcToggle = new ToggleSwitch { Location = new Point(842, 52), Checked = settings.DiscordRpcEnabled };
        rpcToggle.CheckedChanged += (_, _) =>
        {
            settings.DiscordRpcEnabled = rpcToggle.Checked;
            rpc?.SetConfig(settings.DiscordAppId, rpcToggle.Checked);
            SaveSettings();
        };
        rpcCard.Controls.Add(rpcToggle);
    }

    private void AddToggleRow(Control card, string title, string description, int y, int cardWidth,
        bool value, Action<bool> onChanged)
    {
        card.Controls.Add(MakeLabel(title, 20, y, 9.5f, true, false));
        card.Controls.Add(MakeLabel(description, 20, y + 28, 8.5f));
        var toggle = new ToggleSwitch { Location = new Point(cardWidth - 20 - 46, y + 4), Checked = value };
        toggle.CheckedChanged += (_, _) => onChanged(toggle.Checked);
        card.Controls.Add(toggle);
    }

    private void ApplyTheme(string name)
    {
        settings.ThemeName = name;
        Theme.Apply(name);

        // White theme: crosshair must be black by default; dark themes go back to white.
        bool light = name == "Светлая";
        if (light && settings.ColorArgb == Color.White.ToArgb())
            settings.ColorArgb = Color.Black.ToArgb();
        else if (!light && settings.ColorArgb == Color.Black.ToArgb())
            settings.ColorArgb = Color.White.ToArgb();
        RebuildColorSwatches();
        ApplyAll();

        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        foreach (var chip in themeButtons) chip.Selected = chip.Text == name;
        ApplyWindowChrome();
        SaveSettings();
        Invalidate(true);
    }

    // ───────────────────────────── behaviour ─────────────────────────────

    private void SelectPreset(int index)
    {
        catalogSelectedName = null;
        selectedPreset = index;
        settings.HasSelection = true;
        var preset = presets[index];
        settings.Style = preset.Style;
        if (settings.PerStyle.TryGetValue(preset.Style, out var saved))
        {
            settings.Size = Mth.Clamp(saved.Size, 2, 36);
            settings.Thickness = Mth.Clamp(saved.Thickness, 1, 8);
            settings.Gap = Mth.Clamp(saved.Gap, 0, 24);
        }
        else
        {
            settings.Size = preset.Size;
            settings.Thickness = preset.Thickness;
            settings.Gap = preset.Gap;
        }
        SyncControls();
        ApplyAll();
    }

    private void SyncControls()
    {
        sizeSlider.Value = Mth.Clamp(settings.Size, sizeSlider.Minimum, sizeSlider.Maximum);
        thicknessSlider.Value = Mth.Clamp(settings.Thickness, thicknessSlider.Minimum, thicknessSlider.Maximum);
        gapSlider.Value = Mth.Clamp(settings.Gap, gapSlider.Minimum, gapSlider.Maximum);
        opacitySlider.Value = Mth.Clamp(settings.Opacity, opacitySlider.Minimum, opacitySlider.Maximum);
        scaleSlider.Value = Mth.Clamp(settings.CustomScale, scaleSlider.Minimum, scaleSlider.Maximum);
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        sizeValue.Text = settings.Size.ToString();
        thicknessValue.Text = settings.Thickness.ToString();
        gapValue.Text = settings.Gap.ToString();
        opacityValue.Text = settings.Opacity + "%";
        scaleValue.Text = settings.CustomScale.ToString();

        bool custom = settings.Style == ReticleStyle.Custom;
        bool chosen = settings.IsSelected;
        bool knownPreset = selectedPreset >= 0 && selectedPreset < presets.Length;
        selectedName.Text = !chosen ? "Прицел не выбран"
            : custom ? "Свой прицел"
            : knownPreset ? presets[selectedPreset].Name
            : catalogSelectedName ?? settings.Style.ToString();
        editorState.Text = custom && chosen ? "● Свой прицел активен" : "○ Свой прицел не используется";

        Color current = Color.FromArgb(settings.ColorArgb);
        for (int i = 0; i < presetButtons.Length; i++)
        {
            presetButtons[i].Selected = i == selectedPreset;
            presetButtons[i].AccentColor = current;
            presetButtons[i].Invalidate();
        }
        // Catalog tiles must follow the chosen colour too (they were created with the old one).
        foreach (var list in catalogTilesByCategory.Values)
            foreach (var tile in list)
            {
                tile.AccentColor = current;
                tile.Invalidate();
            }
        UpdateColorSelection();
    }

    private void StoreCurrentStyle()
    {
        if (!settings.IsSelected) return;
        var p = new StyleParams
        {
            Size = settings.Size,
            Thickness = settings.Thickness,
            Gap = settings.Gap
        };
        settings.PerStyle[settings.Style] = p;
        if (catalogSelectedName is string name)
            settings.PerPreset[name] = p;
    }

    private void ApplyAll()
    {
        StoreCurrentStyle();
        overlay.Apply(settings);
        preview.Invalidate();
        editorPreview.Invalidate();
        UpdateLabels();
        UpdateRpcPresence();
        ScheduleSave();
    }

    private void ApplySettingsToOverlay()
    {
        selectedPreset = 0;
        if (!settings.IsSelected || settings.Style == ReticleStyle.Custom)
            selectedPreset = -1;
        else
            for (int i = 0; i < presets.Length; i++)
                if (presets[i].Style == settings.Style) { selectedPreset = i; break; }

        SyncControls();
        overlay.Apply(settings);
        preview.Invalidate();
        editorPreview.Invalidate();
        UpdateLabels();
    }

    private void LoadSettings()
    {
        settings.HasSelection = false;   // first launch: white colour, nothing chosen yet
        var loaded = SettingsStore.Load(SettingsPath);
        if (loaded == null)
        {
            // Upgrade from the old JSON settings so an existing reticle does not "disappear".
            loaded = SettingsStore.LoadLegacyJson(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairDot", "settings.json"));
            if (loaded != null) loaded.HasSelection = true;
        }
        if (loaded != null)
        {
            settings.Style = Enum.IsDefined(typeof(ReticleStyle), loaded.Style) ? loaded.Style : ReticleStyle.CrossDot;
            settings.Size = Mth.Clamp(loaded.Size, 2, 36);
            settings.Thickness = Mth.Clamp(loaded.Thickness, 1, 8);
            settings.Gap = Mth.Clamp(loaded.Gap, 0, 24);
            settings.Opacity = Mth.Clamp(loaded.Opacity, 10, 100);
            settings.ColorArgb = loaded.ColorArgb;
            settings.HasSelection = loaded.HasSelection ?? true;   // key missing: a reticle was already in use
            settings.CustomScale = Mth.Clamp(loaded.CustomScale, 1, 8);
            settings.CloseToTray = loaded.CloseToTray;
            settings.AnimatedBackground = loaded.AnimatedBackground;
            settings.DiscordRpcEnabled = loaded.DiscordRpcEnabled;
            settings.DiscordAppId = loaded.DiscordAppId;
            // First run of this build: reset to the exact system24 default theme.
            bool firstNewRun = !File.Exists(SettingsPath) || !File.ReadAllText(SettingsPath).Contains("DiscordAppId=");
            settings.ThemeName = firstNewRun ? "Чёрная" : loaded.ThemeName ?? "Чёрная";
            if (loaded.CustomGrid != null && loaded.CustomGrid.Length == ReticleRenderer.GridN * ReticleRenderer.GridN)
                settings.CustomGrid = loaded.CustomGrid;
            settings.CustomColors.AddRange(loaded.CustomColors.Distinct().Take(MaxCustomColors));
            settings.Profiles.AddRange(loaded.Profiles);
            settings.Favorites.AddRange(loaded.Favorites);
            foreach (var kv in loaded.PerPreset) settings.PerPreset[kv.Key] = kv.Value;
            foreach (var kv in loaded.PerStyle)
                settings.PerStyle[kv.Key] = new StyleParams
                {
                    Size = Mth.Clamp(kv.Value.Size, 2, 36),
                    Thickness = Mth.Clamp(kv.Value.Thickness, 1, 8),
                    Gap = Mth.Clamp(kv.Value.Gap, 0, 24)
                };
        }

        // First run of the system24 build: clean default crosshair + exact default theme.
        bool freshBuild = !File.Exists(SettingsPath) || !File.ReadAllText(SettingsPath).Contains("DiscordAppId=");
        if (freshBuild)
        {
            settings.ThemeName = "Чёрная";
            settings.Style = ReticleStyle.CrossDot;
            settings.HasSelection = true;
            settings.Size = 9;
            settings.Thickness = 2;
            settings.Gap = 5;
            settings.ColorArgb = Color.White.ToArgb();
        }

        if (settings.ThemeName == "Светлая" && settings.ColorArgb == Color.White.ToArgb())
            settings.ColorArgb = Color.Black.ToArgb();

        StoreCurrentStyle();
    }

    private void SaveSettings() => SettingsStore.Save(SettingsPath, settings);
}
