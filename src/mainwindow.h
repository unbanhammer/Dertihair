// Settings window with four tabs. Port of MainForm.cs.
#pragma once
#include "overlay.h"
#include "particles.h"
#include "widgets.h"
#include <QSystemTrayIcon>

class QScrollArea;

class MainWindow : public QWidget
{
public:
    MainWindow();
    ~MainWindow() override;
    void showFromTray();
    void quit();
    void showPage(int index);

protected:
    void paintEvent(QPaintEvent *) override;
    void closeEvent(QCloseEvent *) override;
    void showEvent(QShowEvent *) override;
    void hideEvent(QHideEvent *) override;
    void moveEvent(QMoveEvent *) override;
    void mousePressEvent(QMouseEvent *) override;

private:
    void buildAimPage(QWidget *page);
    void buildEditorPage(QWidget *page);
    void buildCatalogPage(QWidget *page);
    void buildSettingsPage(QWidget *page);
    void buildTray();
    Slider *addSlider(QWidget *parent, const QString &title, int min, int max, int Settings::*field, int x, int y, int w);

    void selectPreset(int index);
    void applyCatalogItem(const ReticlePreset &preset);
    void applyProfile(const Profile &profile);
    void rebuildSwatches();
    void rebuildFavorites();
    void rebuildCatalog();
    void rebuildProfiles();
    void setColor(int argb);
    void setTheme(const QString &name);
    void cycleMonitor();
    void restyle();

    void storeCurrent();
    void applyAll();
    void sync();
    void save() { saveTimer.stop(); settings.save(Settings::path()); }

    Settings settings;
    Overlay overlay;
    ParticleField particles;
    QTimer saveTimer, animTimer;
    QSystemTrayIcon *tray = nullptr;
    bool exiting = false, balloonShown = false;
    int currentPage = 0, selectedPreset = -1;
    QString catalogName, category = QStringLiteral("Все");

    QWidget *pages[4] = {};
    TabButton *tabs[4] = {};
    Preview *preview = nullptr, *editorPreview = nullptr;
    Label *selectedName = nullptr, *editorState = nullptr;
    QVector<Tile *> presetTiles;
    QVector<Swatch *> swatches;
    QVector<Button *> categoryButtons, themeButtons;
    struct SliderRow { Slider *slider; Label *value; int Settings::*field; };
    QVector<SliderRow> sliders;
    PixelGrid *grid = nullptr;
    QWidget *colorPanel = nullptr, *favoritesStrip = nullptr, *profilePanel = nullptr;
    QScrollArea *catalogArea = nullptr;
    Button *monitorButton = nullptr;
};
