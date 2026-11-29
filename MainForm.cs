using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairDot;

public sealed class MainForm : Form
{
    private const string AppName = "Anushair";
    private const int MaxCustomColors = 9;
    private const int TitleHeight = 52;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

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

    private readonly Color[] palette =
    {
        Color.White, Color.FromArgb(0, 255, 190),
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
    private readonly TransPanel[] pages = new TransPanel[3];
    private readonly TabButton[] tabs = new TabButton[3];

    private NotifyIcon? tray;
    private Icon? appIcon;
    private bool startHidden;
    private bool exiting;
    private bool balloonShown;
    private bool chromeApplied;
    private int selectedPreset;

    private string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Anushair", "settings.ini");

    public MainForm(bool startHidden)
    {
        this.startHidden = startHidden;

        LoadSettings();
        Theme.Apply(settings.ThemeName);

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
        };
        FormClosing += OnMainFormClosing;
        FormClosed += (_, _) =>
        {
            particles.Dispose();
            saveTimer.Stop();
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
        Activate();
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
            Font = new Font("Segoe UI", 9.5F)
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
            Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size),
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
        Font = new Font("Segoe UI", 9F);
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
        var name = MakeLabel("ANUSHAIR", 58, 13, 13f, true, false);
        AttachDrag(name);
        titleBar.Controls.Add(logo);
        titleBar.Controls.Add(name);

        string[] tabNames = { "ПРИЦЕЛ", "РЕДАКТОР", "НАСТРОЙКИ" };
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

        BuildAimPage(pages[0]);
        BuildEditorPage(pages[1]);
        BuildSettingsPage(pages[2]);
        ShowPage(0);
    }

    private void ShowPage(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].Visible = i == index;
            tabs[i].Active = i == index;
            tabs[i].Invalidate();
        }
        Invalidate(true);
    }

    private static GlassPanel MakeCard(int x, int y, int w, int h) =>
        new() { Location = new Point(x, y), Size = new Size(w, h), CornerRadius = 12 };

    private static FlatLabel SectionTitle(string text, int x, int y)
    {
        var label = MakeLabel(text, x, y, 9f, true, false);
        label.Bar = true;
        return label;
    }

    private HoverButton MakeButton(string text, Point location, Size size) =>
        new() { Text = text, Location = location, Size = size, Font = new Font("Segoe UI", 9F) };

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
        selectedName.Font = new Font("Segoe UI Semibold", 10F);
        left.Controls.Add(selectedName);

        left.Controls.Add(SectionTitle("ЦВЕТ", 18, 292));
        colorPanel.Location = new Point(14, 320);
        colorPanel.Size = new Size(266, 130);
        colorPanel.WrapContents = true;
        left.Controls.Add(colorPanel);
        RebuildColorSwatches();

        left.Controls.Add(MakeLabel("«+» — добавить свой цвет", 18, 462, 8f));
        left.Controls.Add(MakeLabel("Правая кнопка по своему цвету — удалить", 18, 482, 8f));
        left.Controls.Add(MakeLabel("Настройки применяются сразу", 18, 596, 8f));

        var right = MakeCard(322, 8, 602, 632);
        page.Controls.Add(right);

        right.Controls.Add(SectionTitle("ВЫБОР ПРИЦЕЛА", 20, 17));
        right.Controls.Add(MakeLabel("Выберите форму. Размер, толщина и разрыв запоминаются для каждого прицела.", 20, 43));

        presetPanel.Location = new Point(14, 72);
        presetPanel.Size = new Size(580, 226);
        presetPanel.WrapContents = true;
        presetPanel.AutoScroll = false;
        right.Controls.Add(presetPanel);

        for (int i = 0; i < presets.Length; i++)
        {
            int index = i;
            var tile = new PresetTile(presets[i])
            {
                Size = new Size(174, 70),
                Margin = new Padding(5, 1, 5, 1),
                AccentColor = Color.FromArgb(settings.ColorArgb)
            };
            tile.Click += (_, _) => SelectPreset(index);
            presetButtons[i] = tile;
            presetPanel.Controls.Add(tile);
        }

        right.Controls.Add(SectionTitle("ТОЧНАЯ НАСТРОЙКА", 20, 316));
        AddSlider(right, "Размер", sizeSlider, sizeValue, 2, 36, settings.Size, 18, 348, 268, v => settings.Size = v);
        AddSlider(right, "Разрыв", gapSlider, gapValue, 0, 24, settings.Gap, 302, 348, 268, v => settings.Gap = v);
        AddSlider(right, "Толщина", thicknessSlider, thicknessValue, 1, 8, settings.Thickness, 18, 438, 268, v => settings.Thickness = v);
        AddSlider(right, "Прозрачность", opacitySlider, opacityValue, 10, 100, settings.Opacity, 302, 438, 268, v => settings.Opacity = v);

        var reset = MakeButton("Сбросить параметры", new Point(20, 548), new Size(220, 38));
        reset.Click += (_, _) =>
        {
            settings.PerStyle.Clear();
            settings.HasSelection = true;
            settings.Style = ReticleStyle.CrossDot;
            settings.Size = 9;
            settings.Thickness = 2;
            settings.Gap = 5;
            settings.Opacity = 100;
            settings.ColorArgb = palette[0].ToArgb();
            selectedPreset = 3;
            SyncControls();
            ApplyAll();
        };
        right.Controls.Add(reset);
        right.Controls.Add(MakeLabel("Изменения сохраняются автоматически", 302, 558, 8f));
    }

    private void AddSlider(Control parent, string title, GlassSlider slider, FlatLabel valueLabel,
        int min, int max, int value, int x, int y, int groupWidth, Action<int> setter)
    {
        var group = new TransPanel { Location = new Point(x, y), Size = new Size(groupWidth, 76) };

        var name = MakeLabel(title.ToUpperInvariant(), 10, 7, 8f, true, true);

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

        left.Controls.Add(MakeLabel("Левая кнопка — рисовать,  правая — стирать", 24, 484, 8.5f));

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
        editorState.Font = new Font("Segoe UI Semibold", 9.5F);
        editorState.Location = new Point(20, 280);
        right.Controls.Add(editorState);

        AddSlider(right, "Масштаб пикселя", scaleSlider, scaleValue, 1, 8, settings.CustomScale, 18, 316, 386, v => settings.CustomScale = v);

        // Symmetry row.
        right.Controls.Add(MakeLabel("Симметрия", 20, 410, 9.5f, true, false));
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

        right.Controls.Add(MakeLabel("Цвет и прозрачность — на вкладке «Прицел».", 20, 546, 8.5f));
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

    // ── Page 3: settings ──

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
        general.Controls.Add(MakeLabel("Выйти из программы можно через значок в трее → «Выход».", 20, 262, 8.5f));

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
                Font = new Font("Segoe UI", 9.5F)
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
        games.Controls.Add(MakeLabel("Прицел виден в режиме «Полноэкранный оконный» (Fullscreen Windowed / Borderless).", 20, 54, 9.5f, false, false));
        games.Controls.Add(MakeLabel("Counter-Strike 2:  Настройки → Видео → Режим экрана → «Полноэкранный оконный».", 20, 84, 9f));
        games.Controls.Add(MakeLabel("Fortnite:  Настройки → Видео → Режим окна → «Оконный полноэкранный» (Windowed Fullscreen).", 20, 108, 9f));
        games.Controls.Add(MakeLabel("В настоящем эксклюзивном полноэкранном режиме Windows не показывает чужие окна поверх игры.", 20, 142, 8.5f));
        games.Controls.Add(MakeLabel("Это ограничение системы: обойти его можно только внедрением в игру, а это риск бана.", 20, 162, 8.5f));
    }

    private void AddToggleRow(Control card, string title, string description, int y, int cardWidth,
        bool value, Action<bool> onChanged)
    {
        card.Controls.Add(MakeLabel(title, 20, y, 10f, true, false));
        card.Controls.Add(MakeLabel(description, 20, y + 26, 8.5f));
        var toggle = new ToggleSwitch { Location = new Point(cardWidth - 20 - 46, y + 4), Checked = value };
        toggle.CheckedChanged += (_, _) => onChanged(toggle.Checked);
        card.Controls.Add(toggle);
    }

    private void ApplyTheme(string name)
    {
        settings.ThemeName = name;
        Theme.Apply(name);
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
        selectedName.Text = !chosen ? "Прицел не выбран" : custom ? "Свой прицел" : presets[selectedPreset].Name;
        editorState.Text = custom && chosen ? "● Свой прицел активен" : "○ Свой прицел не используется";

        Color current = Color.FromArgb(settings.ColorArgb);
        for (int i = 0; i < presetButtons.Length; i++)
        {
            presetButtons[i].Selected = i == selectedPreset;
            presetButtons[i].AccentColor = current;
            presetButtons[i].Invalidate();
        }
        UpdateColorSelection();
    }

    private void StoreCurrentStyle()
    {
        if (!settings.IsSelected) return;
        settings.PerStyle[settings.Style] = new StyleParams
        {
            Size = settings.Size,
            Thickness = settings.Thickness,
            Gap = settings.Gap
        };
    }

    private void ApplyAll()
    {
        StoreCurrentStyle();
        overlay.Apply(settings);
        preview.Invalidate();
        editorPreview.Invalidate();
        UpdateLabels();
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
            settings.ThemeName = loaded.ThemeName ?? "Чёрная";
            if (loaded.CustomGrid != null && loaded.CustomGrid.Length == ReticleRenderer.GridN * ReticleRenderer.GridN)
                settings.CustomGrid = loaded.CustomGrid;
            settings.CustomColors.AddRange(loaded.CustomColors.Distinct().Take(MaxCustomColors));
            foreach (var kv in loaded.PerStyle)
                settings.PerStyle[kv.Key] = new StyleParams
                {
                    Size = Mth.Clamp(kv.Value.Size, 2, 36),
                    Thickness = Mth.Clamp(kv.Value.Thickness, 1, 8),
                    Gap = Mth.Clamp(kv.Value.Gap, 0, 24)
                };
        }
        StoreCurrentStyle();
    }

    private void SaveSettings() => SettingsStore.Save(SettingsPath, settings);
}
