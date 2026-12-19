#include "overlay.h"
#include "x11.h"
#include <QBitmap>
#include <QCursor>
#include <QGuiApplication>
#include <QPainter>
#include <QScreen>
#include <QWindow>
#ifdef HAVE_LAYERSHELL
#include <LayerShellQt/Window>
#endif

// A small square in the middle of the screen, not a full-screen surface.
static constexpr int Box = 400;

Overlay::Overlay()
{
    setWindowTitle(QStringLiteral("Dertihair overlay"));
    Qt::WindowFlags flags = Qt::Tool | Qt::FramelessWindowHint | Qt::WindowStaysOnTopHint
                            | Qt::WindowTransparentForInput | Qt::WindowDoesNotAcceptFocus;
#ifdef Q_OS_LINUX
    if (x11::active()) flags |= Qt::X11BypassWindowManagerHint;   // override-redirect: above full-screen windows
#endif
    setWindowFlags(flags);
    setAttribute(Qt::WA_TranslucentBackground);
    setAttribute(Qt::WA_ShowWithoutActivating);
    setFixedSize(Box, Box);

    connect(&timer, &QTimer::timeout, this, [this] { watch(); });
    connect(qApp, &QGuiApplication::screenAdded, this, [this] { place(); });
    connect(qApp, &QGuiApplication::screenRemoved, this, [this] { place(); });
    connect(qApp, &QGuiApplication::primaryScreenChanged, this, [this] { place(); });
}

static QScreen *screenAt(const QPoint &p)
{
    for (QScreen *s : QGuiApplication::screens())
        if (s->geometry().contains(p)) return s;
    return nullptr;
}

QScreen *Overlay::targetScreen() const
{
    const auto screens = QGuiApplication::screens();
    for (QScreen *s : screens)
        if (s->name() == settings.monitor) return s;
    if (x11::active()) {
        // На X11 и Windows курсор виден всегда: сначала полноэкранная игра, потом монитор с курсором.
        if (QScreen *s = x11::fullscreenScreen()) return s;
        if (QScreen *s = screenAt(QCursor::pos())) return s;
    }
    // На Wayland «активный монитор» ведёт сам композитор (см. place).
    return QGuiApplication::primaryScreen();
}

void Overlay::start()
{
    started = true;
    winId();   // create the native window before it is shown
#ifdef HAVE_LAYERSHELL
    if (QGuiApplication::platformName().startsWith(QLatin1String("wayland"))) {
        if (auto *layer = LayerShellQt::Window::get(windowHandle())) {
            using L = LayerShellQt::Window;
            layer->setLayer(L::LayerOverlay);
            layer->setAnchors(L::Anchors());              // no anchors = centred
            layer->setExclusiveZone(-1);                  // centre on the whole screen, ignore panels
            layer->setKeyboardInteractivity(L::KeyboardInteractivityNone);
            layer->setScope(QStringLiteral("dertihair"));
            wantsActiveScreen = settings.monitor.isEmpty();
            layer->setWantsToBeOnActiveScreen(wantsActiveScreen);
            layerShell = true;
        }
    }
#endif
    place();
    show();
    timer.start(250);
}

void Overlay::place()
{
    if (!started) return;
    QScreen *s = targetScreen();
    if (!s) return;
    const bool moved = windowHandle() && windowHandle()->screen() != s;
    if (layerShell) {
        // Авто: слой сам следует за активным экраном. Выбранный монитор: пересаживаем слой.
#ifdef HAVE_LAYERSHELL
        if (auto *layer = LayerShellQt::Window::get(windowHandle())) {
            const bool autoMode = settings.monitor.isEmpty();
            if (autoMode != wantsActiveScreen) {
                wantsActiveScreen = autoMode;
                layer->setWantsToBeOnActiveScreen(autoMode);
            }
            if (!autoMode && layer->screen() != s) {
                const bool shown = isVisible();
                if (shown) hide();
                layer->setScreen(s);
                if (shown) show();
            }
        }
#endif
        update();
        return;
    }
    if (moved) {
        windowHandle()->setScreen(s);
        const QRect g = s->geometry();
        move(g.x() + (g.width() - Box) / 2, g.y() + (g.height() - Box) / 2);
    }
    update();
}

void Overlay::watch()
{
    place();
    if (x11::active()) {
        raise();
        updateMask();
    }
}

// Without an X11 compositor there is no transparency, so cut the window to the reticle's shape.
void Overlay::updateMask()
{
    if (!x11::active()) return;
    if (x11::composited()) {
        clearMask();
        return;
    }
    QImage img(Box, Box, QImage::Format_ARGB32_Premultiplied);
    img.fill(Qt::transparent);
    {
        QPainter p(&img);
        if (settings.hasSelection)
            drawReticle(p, Box / 2.0, Box / 2.0, settings.style, settings.effectiveSize(), settings.thickness,
                        settings.gap, Qt::white, 100, settings.customGrid);
    }
    const QRegion region(QBitmap::fromImage(img.createAlphaMask()));
    setMask(region.isEmpty() ? QRegion(0, 0, 1, 1) : region);
}

void Overlay::apply(const Settings &s)
{
    const bool monitorChanged = s.monitor != settings.monitor;
    settings = s;
    if (!started) {
        start();
    } else if (monitorChanged) {
        place();
    }
    updateMask();
    update();
}

void Overlay::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setCompositionMode(QPainter::CompositionMode_Source);
    p.fillRect(rect(), Qt::transparent);
    p.setCompositionMode(QPainter::CompositionMode_SourceOver);
    if (settings.hasSelection)
        drawReticle(p, Box / 2.0, Box / 2.0, settings.style, settings.effectiveSize(), settings.thickness,
                    settings.gap, QColor::fromRgba(QRgb(settings.color)), settings.opacity, settings.customGrid);
}
