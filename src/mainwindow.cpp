#include "mainwindow.h"
#include "catalog.h"
#include <QApplication>
#include <QCloseEvent>
#include <QColorDialog>
#include <QDir>
#include <QFile>
#include <QGuiApplication>
#include <QMenu>
#include <QMouseEvent>
#include <QScreen>
#include <QScrollArea>
#include <QScrollBar>
#include <QSettings>
#include <QStandardPaths>
#include <QTimer>
#include <QWindow>

static const ReticlePreset Presets[9] = {
    {"Точка", ReticleStyle::Dot, 6, 2, 0},           {"Кольцо", ReticleStyle::Ring, 18, 2, 0},
    {"Классический крест", ReticleStyle::Cross, 10, 2, 4}, {"Крест с точкой", ReticleStyle::CrossDot, 9, 2, 5},
    {"Квадрат", ReticleStyle::Square, 14, 2, 0},     {"Ромб", ReticleStyle::Diamond, 14, 2, 0},
    {"Т-образный", ReticleStyle::TShape, 9, 2, 4},   {"Четыре штриха", ReticleStyle::Ticks, 12, 2, 4},
    {"Орбита", ReticleStyle::CircleCross, 16, 2, 0}};

static const QRgb Palette[9] = {qRgb(255, 255, 255), qRgb(0, 0, 0), qRgb(0, 255, 190), qRgb(255, 55, 190),
                                qRgb(255, 75, 75), qRgb(255, 220, 55), qRgb(125, 255, 70), qRgb(85, 155, 255),
                                qRgb(180, 110, 255)};

static const char *const Favorites = "Избранное";

static QString autostartFile()
{
    return QStandardPaths::writableLocation(QStandardPaths::GenericConfigLocation) + "/autostart/dertihair.desktop";
}

#ifdef Q_OS_WIN
static QString autostartKey()
{
    return QStringLiteral(R"(HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run)");
}

static bool autostartEnabled()
{
    QSettings s(autostartKey(), QSettings::NativeFormat);
    return s.contains("Dertihair");
}

static void setAutostart(bool on)
{
    QSettings s(autostartKey(), QSettings::NativeFormat);
    if (on)
        s.setValue("Dertihair", QStringLiteral("\"%1\" --tray").arg(QCoreApplication::applicationFilePath()));
    else
        s.remove("Dertihair");
}
#else
static bool autostartEnabled()
{
    return QFile::exists(autostartFile());
}

static void setAutostart(bool on)
{
    if (!on) {
        QFile::remove(autostartFile());
        return;
    }
    QDir().mkpath(QFileInfo(autostartFile()).absolutePath());
    QFile f(autostartFile());
    if (f.open(QIODevice::WriteOnly))
        f.write(QStringLiteral("[Desktop Entry]\nType=Application\nName=Dertihair\nExec=\"%1\" --tray\nIcon=dertihair\n")
                    .arg(QCoreApplication::applicationFilePath()).toUtf8());
}
#endif

static QString monitorLabel(const QString &name)
{
#ifdef Q_OS_WIN
    // На Windows name() — имя устройства вида \\.\DISPLAY1, показываем по-человечески.
    const auto screens = QGuiApplication::screens();
    for (int i = 0; i < screens.size(); ++i)
        if (screens[i]->name() == name)
            return QStringLiteral("Монитор %1%2").arg(i + 1)
                .arg(screens[i] == QGuiApplication::primaryScreen() ? QStringLiteral(" (основной)") : QString());
#endif
    return name;
}

static const CatalogItem *findCatalog(const QString &name)
{
    for (const auto &item : catalog())
        if (name == QString::fromUtf8(item.preset.name)) return &item;
    return nullptr;
}

static void clearChildren(QWidget *w)
{
    for (QWidget *c : w->findChildren<QWidget *>(Qt::FindDirectChildrenOnly)) {
        c->hide();
        c->deleteLater();
    }
}

static Label *section(const QString &text, QWidget *parent, int x, int y)
{
    return new Label(text, parent, x, y, 11, QFont::Medium, Label::Normal);
}

static Label *hint(const QString &text, QWidget *parent, int x, int y)
{
    return new Label(text, parent, x, y, 9, QFont::Normal, Label::Dim);
}

MainWindow::MainWindow() : particles(940, 700)
{
    settings.load(Settings::path());
    applyTheme(settings.theme);
    storeCurrent();
    if (settings.hasSelection && settings.style != ReticleStyle::Custom)
        for (int i = 8; i >= 0; --i)
            if (Presets[i].style == settings.style) selectedPreset = i;

    setWindowTitle("Dertihair");
    setWindowFlags(Qt::Window | Qt::FramelessWindowHint);
    setFixedSize(940, 700);     // fixed size also makes tiling compositors float the window
    setFont(uiFont(10));

    for (int i = 0; i < 4; ++i) {
        pages[i] = new QWidget(this);
        pages[i]->setGeometry(0, 56, 940, 644);
        pages[i]->setVisible(i == 0);
    }

    new Label("Dertihair", this, 60, 19, 13, QFont::Medium, Label::Normal);
    const char *names[4] = {"Прицел", "Редактор", "Каталог", "Настройки"};
    for (int i = 0; i < 4; ++i) {
        tabs[i] = new TabButton(names[i], this);
        tabs[i]->setGeometry(240 + i * 104, 0, 104, 56);
        tabs[i]->clicked = [this, i] { showPage(i); };
    }
    tabs[0]->active = true;
    auto *minimize = new CaptionButton(false, this);
    minimize->setGeometry(844, 0, 48, 56);
    minimize->clicked = [this] { showMinimized(); };
    auto *closeButton = new CaptionButton(true, this);
    closeButton->setGeometry(892, 0, 48, 56);
    closeButton->clicked = [this] { close(); };

    buildAimPage(pages[0]);
    buildEditorPage(pages[1]);
    buildCatalogPage(pages[2]);
    buildSettingsPage(pages[3]);
    buildTray();
    restyle();

    saveTimer.setSingleShot(true);
    saveTimer.setInterval(400);
    connect(&saveTimer, &QTimer::timeout, this, [this] { save(); });
    connect(&animTimer, &QTimer::timeout, this, [this] {
        particles.step(underMouse() ? QPointF(mapFromGlobal(QCursor::pos())) : QPointF(-1000, -1000));
        update();
    });
    animTimer.setInterval(16);
    connect(qApp, &QCoreApplication::aboutToQuit, this, [this] { save(); });

    sync();
    overlay.apply(settings);
    showPage(0);
}

MainWindow::~MainWindow() = default;

// ───────────────────────────── window ─────────────────────────────

void MainWindow::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.fillRect(rect(), theme().bg);
    if (settings.animatedBackground) particles.draw(p, theme().line);
    p.setPen(theme().borderSoft);
    p.drawLine(0, 56, width(), 56);
    p.setPen(theme().border);
    p.drawRect(0, 0, width() - 1, height() - 1);

    // The mark: the product's own reticle inside a quiet tile.
    p.setRenderHint(QPainter::Antialiasing);
    p.setPen(QPen(theme().border, 1));
    p.setBrush(theme().card);
    p.drawRoundedRect(QRectF(20.5, 14.5, 28, 28), 8, 8);
    drawReticle(p, 34.5, 28.5, ReticleStyle::CrossDot, 6, 1.6, 4, theme().accent, 100);
}

void MainWindow::showEvent(QShowEvent *)
{
    if (settings.animatedBackground) animTimer.start();
}

void MainWindow::hideEvent(QHideEvent *) { animTimer.stop(); }

// Dragging shakes the dots. Wayland never tells a window where it is, so this is X11 only.
void MainWindow::moveEvent(QMoveEvent *e)
{
    const QPointF d = e->pos() - e->oldPos();
    if (isVisible() && std::abs(d.x()) < 80 && std::abs(d.y()) < 80) particles.shake(d);
}

void MainWindow::mousePressEvent(QMouseEvent *e)
{
    if (e->button() == Qt::LeftButton && e->position().y() < 56 && windowHandle())
        windowHandle()->startSystemMove();
}

void MainWindow::closeEvent(QCloseEvent *e)
{
    save();
    if (exiting) return;
    if (!settings.closeToTray) {
        quit();
        return;
    }
    e->ignore();
    hide();
    if (tray && !balloonShown) {
        balloonShown = true;
        tray->showMessage(QStringLiteral("Dertihair"),
                          QStringLiteral("Работает в фоне. Значок в трее или в панели вернёт окно."));
    }
}

void MainWindow::showFromTray()
{
    showNormal();
    raise();
    activateWindow();
}

void MainWindow::quit()
{
    exiting = true;
    save();
    QCoreApplication::quit();
}

void MainWindow::showPage(int index)
{
    currentPage = index;
    for (int i = 0; i < 4; ++i) {
        pages[i]->setVisible(i == index);
        tabs[i]->active = i == index;
        tabs[i]->update();
    }
}

void MainWindow::buildTray()
{
    auto *menu = new QMenu(this);
    connect(menu->addAction("Открыть Dertihair"), &QAction::triggered, this, [this] { showFromTray(); });
    menu->addSeparator();
    connect(menu->addAction("Выход"), &QAction::triggered, this, [this] { quit(); });

    tray = new QSystemTrayIcon(windowIcon().isNull() ? qApp->windowIcon() : windowIcon(), this);
    tray->setToolTip("Dertihair");
    tray->setContextMenu(menu);
    connect(tray, &QSystemTrayIcon::activated, this, [this](QSystemTrayIcon::ActivationReason r) {
        if (r == QSystemTrayIcon::Trigger) showFromTray();
    });
    tray->show();   // appears later too if the panel starts after us
}

// ───────────────────────────── page 1: reticle ─────────────────────────────

Slider *MainWindow::addSlider(QWidget *parent, const QString &title, int min, int max, int Settings::*field,
                              int x, int y, int w)
{
    hint(title, parent, x, y);
    auto *value = new Label(QString(), parent, 0, 0, 10, QFont::Normal, Label::Accent);
    value->setBox(QRect(x + w - 48, y - 2, 48, 16), Qt::AlignRight | Qt::AlignVCenter);
    auto *slider = new Slider(parent, min, max, settings.*field);
    slider->setGeometry(x, y + 20, w, 28);
    slider->changed = [this, field](int v) {
        settings.*field = v;
        applyAll();
    };
    sliders << SliderRow{slider, value, field};
    return slider;
}

void MainWindow::buildAimPage(QWidget *page)
{
    auto *left = new Card(page, 16, 16, 292, 612);
    section("Предпросмотр", left, 20, 16);
    preview = new Preview(settings, left);
    preview->setGeometry(20, 48, 252, 240);
    selectedName = new Label(QString(), left, 0, 0, 10, QFont::Normal, Label::Normal);
    selectedName->setBox(QRect(20, 300, 252, 20), Qt::AlignCenter);
    section("Цвет", left, 20, 348);
    colorPanel = new QWidget(left);
    colorPanel->setGeometry(20, 380, 252, 168);
    rebuildSwatches();
    hint("Плюс добавляет цвет, правый клик удаляет", left, 20, 560);
    hint("Всё применяется и сохраняется сразу", left, 20, 584);

    auto *right = new Card(page, 324, 16, 600, 612);
    section("Выбор прицела", right, 20, 16);
    hint("Размер, толщина и разрыв запоминаются для каждой формы", right, 20, 42);
    for (int i = 0; i < 9; ++i) {
        auto *tile = new Tile(Presets[i], right);
        tile->setGeometry(20 + (i % 3) * 190, 72 + (i / 3) * 72, 180, 64);
        tile->clicked = [this, i] { selectPreset(i); };
        presetTiles << tile;
    }

    hint("Избранное", right, 20, 300);
    favoritesStrip = new QWidget(right);
    favoritesStrip->setGeometry(20, 324, 560, 36);
    rebuildFavorites();
    auto *toCatalog = new Button("Открыть каталог прицелов", right, QRect(20, 376, 560, 36));
    toCatalog->clicked = [this] { showPage(2); };

    section("Точная настройка", right, 20, 436);
    auto *reset = new Button("Сбросить параметры", right, QRect(412, 430, 168, 28));
    reset->clicked = [this] {
        settings.perStyle.clear();
        settings.hasSelection = true;
        settings.style = ReticleStyle::CrossDot;
        settings.size = 9;
        settings.thickness = 2;
        settings.gap = 5;
        settings.opacity = 100;
        settings.color = int(theme().light ? Palette[1] : Palette[0]);
        selectedPreset = 3;
        catalogName.clear();
        applyAll();
    };
    addSlider(right, "Размер", 2, 36, &Settings::size, 20, 476, 272);
    addSlider(right, "Разрыв", 0, 24, &Settings::gap, 308, 476, 272);
    addSlider(right, "Толщина", 1, 8, &Settings::thickness, 20, 540, 272);
    addSlider(right, "Прозрачность", 10, 100, &Settings::opacity, 308, 540, 272);
}

void MainWindow::rebuildSwatches()
{
    clearChildren(colorPanel);
    swatches.clear();
    int n = 0;
    auto place = [&](Swatch *s) {
        s->setGeometry((n % 6) * 42, (n / 6) * 42, 40, 40);
        ++n;
        s->show();
    };
    auto add = [&](int argb, bool custom) {
        auto *s = new Swatch(colorPanel, QColor::fromRgba(QRgb(argb)));
        s->selected = argb == settings.color;
        s->clicked = [this, argb] { setColor(argb); };
        if (custom)
            s->rightClicked = [this, argb] {
                settings.customColors.removeAll(argb);
                rebuildSwatches();
                save();
            };
        swatches << s;
        place(s);
    };
    for (QRgb c : Palette) add(int(c), false);
    for (int c : settings.customColors) add(c, true);
    if (settings.customColors.size() < 9) {
        auto *s = new Swatch(colorPanel, Qt::white, true);
        s->clicked = [this] {
            const QColor c = QColorDialog::getColor(QColor::fromRgba(QRgb(settings.color)), this, "Свой цвет",
                                                    QColorDialog::DontUseNativeDialog);
            if (!c.isValid()) return;
            const int argb = int(c.rgb());
            bool known = settings.customColors.contains(argb);
            for (QRgb p : Palette) known |= int(p) == argb;
            if (!known && settings.customColors.size() < 9) settings.customColors << argb;
            settings.color = argb;
            rebuildSwatches();
            applyAll();
        };
        place(s);
    }
}

void MainWindow::setColor(int argb)
{
    settings.color = argb;
    applyAll();
}

void MainWindow::rebuildFavorites()
{
    clearChildren(favoritesStrip);
    int x = 0;
    for (const QString &name : settings.favorites) {
        const CatalogItem *item = findCatalog(name);
        if (!item || x + 116 > favoritesStrip->width()) continue;
        auto *b = new Button(name, favoritesStrip, QRect(x, 2, 114, 32));
        b->clicked = [this, preset = item->preset] { applyCatalogItem(preset); };
        b->show();
        x += 118;
    }
}

// ───────────────────────────── page 2: editor ─────────────────────────────

void MainWindow::buildEditorPage(QWidget *page)
{
    auto *left = new Card(page, 16, 16, 472, 612);
    section("Холст 21 × 21", left, 20, 16);
    grid = new PixelGrid(left);
    grid->setGeometry(20, 48, 432, 432);
    grid->cells = settings.customGrid;
    grid->changed = [this] {
        settings.customGrid = grid->cells;
        settings.hasSelection = true;
        settings.style = ReticleStyle::Custom;
        selectedPreset = -1;
        catalogName.clear();
        applyAll();
    };
    hint("Левая кнопка рисует, правая стирает", left, 20, 496);
    auto load = [this](const QString &cells) {
        grid->cells = cells;
        grid->update();
        grid->changed();
    };
    (new Button("Очистить", left, QRect(20, 524, 136, 36)))->clicked = [load] { load(QString(GridN * GridN, '0')); };
    (new Button("Шаблон: крест", left, QRect(164, 524, 144, 36)))->clicked = [load] { load(defaultGrid()); };
    (new Button("Шаблон: точка", left, QRect(316, 524, 136, 36)))->clicked = [load] {
        QString g(GridN * GridN, '0');
        for (int y = GridN / 2 - 1; y <= GridN / 2 + 1; ++y)
            for (int x = GridN / 2 - 1; x <= GridN / 2 + 1; ++x) g[y * GridN + x] = '1';
        load(g);
    };
    new Label("Симметрия", left, 20, 578, 10, QFont::Normal, Label::Normal);
    hint("зеркально по обеим осям", left, 100, 579);
    (new Toggle(left, 388, 576, false))->changed = [this](bool on) { grid->symmetry = on; };

    auto *right = new Card(page, 504, 16, 420, 612);
    section("Предпросмотр", right, 20, 16);
    editorPreview = new Preview(settings, right);
    editorPreview->setGeometry(20, 48, 380, 320);
    editorState = new Label(QString(), right, 20, 384, 10, QFont::Normal, Label::Dim);
    addSlider(right, "Масштаб пикселя", 1, 8, &Settings::customScale, 20, 420, 380);
    (new Button("Использовать свой прицел", right, QRect(20, 500, 380, 40), true))->clicked = [this] {
        settings.hasSelection = true;
        settings.style = ReticleStyle::Custom;
        selectedPreset = -1;
        catalogName.clear();
        applyAll();
    };
    hint("Цвет и прозрачность — на вкладке «Прицел»", right, 20, 560);
}

// ───────────────────────────── page 3: catalog ─────────────────────────────

void MainWindow::buildCatalogPage(QWidget *page)
{
    auto *sidebar = new Card(page, 16, 16, 200, 612);
    section("Категории", sidebar, 20, 16);
    const char *cats[7] = {"Все", "Точки", "Кольца", "Кресты", "Фигуры", "Комбинированные", Favorites};
    for (int i = 0; i < 7; ++i) {
        const QString name = QString::fromUtf8(cats[i]);
        auto *b = new Button(name, sidebar, QRect(20, 48 + i * 40, 160, 36));
        b->selected = name == category;
        b->clicked = [this, name] {
            category = name;
            for (Button *c : categoryButtons) {
                c->selected = c->text == name;
                c->update();
            }
            rebuildCatalog();
        };
        categoryButtons << b;
    }
    section("Профили", sidebar, 20, 348);
    (new Button("Сохранить профиль", sidebar, QRect(20, 376, 160, 36)))->clicked = [this] {
        settings.profiles << Profile{"Профиль " + QString::number(settings.profiles.size() + 1), settings.style,
                                     settings.size, settings.thickness, settings.gap, settings.opacity,
                                     settings.color, settings.customScale, settings.customGrid};
        save();
        rebuildProfiles();
    };
    auto *profileArea = new QScrollArea(sidebar);
    profileArea->setHorizontalScrollBarPolicy(Qt::ScrollBarAlwaysOff);
    profileArea->setGeometry(20, 424, 160, 172);
    profilePanel = new QWidget;
    profileArea->setWidget(profilePanel);
    rebuildProfiles();

    auto *library = new Card(page, 232, 16, 692, 612);
    section("Каталог прицелов", library, 20, 16);
    auto *tip = new Label("Правый клик — в избранное", library, 0, 0, 9, QFont::Normal, Label::Dim);
    tip->setBox(QRect(300, 18, 352, 14), Qt::AlignRight | Qt::AlignVCenter);
    catalogArea = new QScrollArea(library);
    catalogArea->setHorizontalScrollBarPolicy(Qt::ScrollBarAlwaysOff);
    catalogArea->setVerticalScrollBarPolicy(Qt::ScrollBarAlwaysOn);
    catalogArea->setGeometry(20, 48, 652, 548);
    rebuildCatalog();
}

void MainWindow::rebuildCatalog()
{
    auto *panel = new QWidget;
    int n = 0;
    for (const auto &item : catalog()) {
        const QString name = QString::fromUtf8(item.preset.name);
        if (category == QString::fromUtf8(Favorites) ? !settings.favorites.contains(name)
            : category != "Все" && category != QString::fromUtf8(item.category))
            continue;
        auto *tile = new Tile(item.preset, panel);
        tile->setGeometry((n % 4) * 160, (n / 4) * 72, 152, 64);
        tile->favorite = settings.favorites.contains(name);
        tile->selected = name == catalogName;
        tile->color = QColor::fromRgba(QRgb(settings.color));
        tile->clicked = [this, preset = item.preset] { applyCatalogItem(preset); };
        tile->rightClicked = [this, name] {
            if (!settings.favorites.removeAll(name)) settings.favorites << name;
            save();
            rebuildFavorites();
            // Deferred: the clicked tile must outlive its own handler.
            QTimer::singleShot(0, this, [this] {
                const int y = catalogArea->verticalScrollBar()->value();
                rebuildCatalog();
                catalogArea->verticalScrollBar()->setValue(y);
            });
        };
        ++n;
    }
    panel->resize(640, qMax(1, (n + 3) / 4 * 72));
    catalogArea->setWidget(panel);     // deletes the previous panel
}

void MainWindow::rebuildProfiles()
{
    clearChildren(profilePanel);
    int y = 0;
    for (int i = 0; i < settings.profiles.size(); ++i) {
        auto *b = new Button(settings.profiles[i].name, profilePanel, QRect(0, y, 144, 32));
        b->clicked = [this, i] { applyProfile(settings.profiles[i]); };
        b->rightClicked = [this, i] {
            settings.profiles.removeAt(i);
            save();
            rebuildProfiles();
        };
        b->show();
        y += 36;
    }
    profilePanel->resize(144, qMax(1, y));
}

void MainWindow::applyProfile(const Profile &p)
{
    settings.style = p.style;
    settings.size = qBound(2, p.size, 36);
    settings.thickness = qBound(1, p.thickness, 8);
    settings.gap = qBound(0, p.gap, 24);
    settings.opacity = qBound(10, p.opacity, 100);
    settings.color = p.color;
    settings.customScale = qBound(1, p.customScale, 8);
    if (p.customGrid.size() == GridN * GridN) settings.customGrid = p.customGrid;
    settings.hasSelection = true;
    selectedPreset = -1;
    catalogName = p.name;
    grid->cells = settings.customGrid;
    grid->update();
    applyAll();
}

// ───────────────────────────── page 4: settings ─────────────────────────────

void MainWindow::buildSettingsPage(QWidget *page)
{
    auto *general = new Card(page, 16, 16, 440, 280);
    section("Общие", general, 20, 16);
    auto row = [&](const QString &title, const QString &text, int y, bool value, std::function<void(bool)> fn) {
        new Label(title, general, 20, y, 10, QFont::Normal, Label::Normal);
        hint(text, general, 20, y + 20);
        (new Toggle(general, 356, y + 2, value))->changed = fn;
    };
    row("Автозагрузка", "Запускать при входе, сразу в трее", 52, autostartEnabled(), setAutostart);
    row("Сворачивать в трей", "При закрытии окно прячется, не выходит", 116, settings.closeToTray, [this](bool v) {
        settings.closeToTray = v;
        save();
    });
    row("Анимированный фон", "Выключите, если нужен максимум FPS", 180, settings.animatedBackground, [this](bool v) {
        settings.animatedBackground = v;
        v ? animTimer.start() : animTimer.stop();
        update();
        save();
    });
    hint("Выход: значок в трее или dertihair --quit", general, 20, 244);

    auto *themeCard = new Card(page, 472, 16, 452, 280);
    section("Тема", themeCard, 20, 16);
    for (int i = 0; i < themes().size(); ++i) {
        auto *chip = new Button(themes()[i].name, themeCard, QRect(20 + (i % 2) * 216, 56 + (i / 2) * 60, 196, 44));
        chip->dot = themes()[i].accent;
        chip->selected = themes()[i].name == theme().name;
        chip->clicked = [this, name = themes()[i].name] { setTheme(name); };
        themeButtons << chip;
    }
    hint("Тема меняет цвета интерфейса и фона", themeCard, 20, 248);

    auto *games = new Card(page, 16, 312, 908, 316);
    section("Игры и монитор", games, 20, 16);
    new Label("Для игр выбирайте режим «Полноэкранный оконный» (Borderless)", games, 20, 64, 10, QFont::Normal,
              Label::Normal);
#ifdef Q_OS_WIN
    hint("Прицел виден поверх окон и полноэкранных без рамки (borderless)", games, 20, 92);
    hint("В эксклюзивном полноэкранном режиме прицел может не показываться", games, 20, 112);
#else
    hint("Wayland: оверлей работает в KDE Plasma, Hyprland, Sway и других с wlr-layer-shell", games, 20, 92);
    hint("GNOME: запуск через XWayland, поверх нативных Wayland-игр прицел может не отображаться", games, 20, 112);
#endif
    monitorButton = new Button(QString(), games, QRect(20, 240, 420, 36));
    monitorButton->clicked = [this] { cycleMonitor(); };
#ifdef Q_OS_WIN
    hint("«Авто» берёт монитор с игрой, иначе — с курсором", games, 456, 252);
#else
    hint("«Авто» берёт активный монитор; на X11 — с полноэкранной игрой", games, 456, 252);
#endif
}

void MainWindow::cycleMonitor()
{
    QStringList names{QString()};
    for (QScreen *s : QGuiApplication::screens()) names << s->name();
    settings.monitor = names[(qMax(0, names.indexOf(settings.monitor)) + 1) % names.size()];
    applyAll();
}

void MainWindow::setTheme(const QString &name)
{
    settings.theme = name;
    applyTheme(name);
    if (theme().light && settings.color == int(Palette[0])) settings.color = int(Palette[1]);
    else if (!theme().light && settings.color == int(Palette[1])) settings.color = int(Palette[0]);
    for (Button *chip : themeButtons) chip->selected = chip->text == name;
    restyle();
    applyAll();
    save();
}

// The few stock Qt widgets (scroll bars, text field, tray menu) follow the theme through a stylesheet.
void MainWindow::restyle()
{
    const Theme &t = theme();
    qApp->setStyleSheet(QStringLiteral(
        "QScrollArea, QScrollArea > QWidget > QWidget { background: transparent; border: none; }"
        "QScrollBar:vertical { background: transparent; border: none; width: 8px; margin: 2px; }"
        "QScrollBar::handle:vertical { background: %2; border-radius: 4px; min-height: 24px; }"
        "QScrollBar::add-line, QScrollBar::sub-line { height: 0; }"
        "QScrollBar::add-page, QScrollBar::sub-page { background: none; }"
        "QLineEdit { background: %3; color: %4; border: 1px solid %2; border-radius: 6px; padding: 2px 8px; }"
        "QMenu { background: %1; color: %4; border: 1px solid %2; border-radius: 8px; padding: 4px; }"
        "QMenu::item { padding: 6px 16px; border-radius: 6px; }"
        "QMenu::item:selected { background: %3; }")
        .arg(t.bg.name(), t.border.name(), t.selFill.name(), t.text.name()));
}

// ───────────────────────────── behaviour ─────────────────────────────

void MainWindow::selectPreset(int index)
{
    catalogName.clear();
    selectedPreset = index;
    const ReticlePreset &p = Presets[index];
    const StyleParams v = settings.perStyle.value(p.style, {p.size, p.thickness, p.gap});
    settings.hasSelection = true;
    settings.style = p.style;
    settings.size = v.size;
    settings.thickness = v.thickness;
    settings.gap = v.gap;
    applyAll();
}

void MainWindow::applyCatalogItem(const ReticlePreset &preset)
{
    catalogName = QString::fromUtf8(preset.name);
    const StyleParams v = settings.perPreset.value(catalogName, {preset.size, preset.thickness, preset.gap});
    settings.hasSelection = true;
    settings.style = preset.style;
    settings.size = v.size;
    settings.thickness = v.thickness;
    settings.gap = v.gap;
    selectedPreset = -1;
    applyAll();
    showPage(0);
}

void MainWindow::storeCurrent()
{
    if (!settings.hasSelection) return;
    const StyleParams p{settings.size, settings.thickness, settings.gap};
    settings.perStyle[settings.style] = p;
    if (!catalogName.isEmpty()) settings.perPreset[catalogName] = p;
}

// Push the settings into every widget.
void MainWindow::sync()
{
    for (const SliderRow &r : sliders) {
        r.slider->setValue(settings.*r.field);
        const QString v = QString::number(settings.*r.field);
        r.value->setText(r.field == &Settings::opacity ? v + "%" : v);
    }
    const bool custom = settings.style == ReticleStyle::Custom, chosen = settings.hasSelection;
    selectedName->setText(!chosen ? QStringLiteral("Прицел не выбран")
                          : custom ? QStringLiteral("Свой прицел")
                          : selectedPreset >= 0 ? QString::fromUtf8(Presets[selectedPreset].name)
                          : !catalogName.isEmpty() ? catalogName : styleName(settings.style));
    editorState->setText(custom && chosen ? QStringLiteral("Свой прицел активен")
                                          : QStringLiteral("Свой прицел не используется"));
    editorState->setRole(custom && chosen ? Label::Normal : Label::Dim);

    const QColor color = QColor::fromRgba(QRgb(settings.color));
    for (int i = 0; i < presetTiles.size(); ++i) {
        presetTiles[i]->selected = i == selectedPreset;
        presetTiles[i]->color = color;
        presetTiles[i]->update();
    }
    for (Swatch *s : swatches) {
        s->selected = s->color == color;
        s->update();
    }
    if (catalogArea && catalogArea->widget())
        for (QWidget *w : catalogArea->widget()->findChildren<QWidget *>())
            if (auto *t = dynamic_cast<Tile *>(w)) {
                t->color = color;
                t->selected = QString::fromUtf8(t->preset.name) == catalogName;
                t->update();
            }
    monitorButton->text = "Монитор: " + (settings.monitor.isEmpty() ? QStringLiteral("Авто") : monitorLabel(settings.monitor));
    preview->update();
    editorPreview->update();
    update();
}

void MainWindow::applyAll()
{
    storeCurrent();
    overlay.apply(settings);
    sync();
    showPage(currentPage);
    saveTimer.start();
}
