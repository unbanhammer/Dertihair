#include "widgets.h"
#include <QFontDatabase>
#include <QFontMetrics>
#include <QMouseEvent>
#include <cmath>

QFont uiFont(qreal pt, QFont::Weight weight)
{
    static const QString family = [] {
#ifdef Q_OS_WIN
        // Segoe UI есть в любой Windows и содержит кириллицу; сторонние шрифты на Windows
        // могут приехать без нужных начертаний, поэтому не рискуем.
        return QStringLiteral("Segoe UI");
#else
        const QStringList have = QFontDatabase::families();
        for (const char *f : {"Inter", "Adwaita Sans", "Noto Sans", "Liberation Sans"})
            if (have.contains(QLatin1String(f))) return QString::fromLatin1(f);
        return QFontDatabase::systemFont(QFontDatabase::GeneralFont).family();
#endif
    }();
    QFont f(family);
    f.setPixelSize(qRound(pt * 96 / 72));   // same layout whatever the system font DPI is
    f.setWeight(weight);
    return f;
}

QFont monoFont(qreal pt)
{
    static const QString family = [] {
#ifdef Q_OS_WIN
        return QStringLiteral("Consolas");
#else
        const QStringList have = QFontDatabase::families();
        for (const char *f : {"JetBrains Mono", "JetBrainsMono Nerd Font", "Adwaita Mono", "DejaVu Sans Mono"})
            if (have.contains(QLatin1String(f))) return QString::fromLatin1(f);
        return QFontDatabase::systemFont(QFontDatabase::FixedFont).family();
#endif
    }();
    QFont f(family);
    f.setPixelSize(qRound(pt * 96 / 72));
    return f;
}

QColor mix(const QColor &a, const QColor &b, qreal t)
{
    return QColor(qRound(a.red() + (b.red() - a.red()) * t), qRound(a.green() + (b.green() - a.green()) * t),
                  qRound(a.blue() + (b.blue() - a.blue()) * t));
}

// One hairline for every outline: the text colour of the ramp at low opacity.
QColor hairline(QColor base, qreal strength)
{
    QColor c = base;
    c.setAlphaF(strength);
    return c;
}

Label::Label(const QString &t, QWidget *parent, int x, int y, qreal pt, QFont::Weight weight, Role role)
    : QWidget(parent), text(t), role(role)
{
    setAttribute(Qt::WA_TransparentForMouseEvents);
    setFont(role == Accent ? monoFont(pt) : uiFont(pt, weight));
    move(x, y);
    fit();
}

void Label::setText(const QString &t)
{
    text = t;
    fit();
    update();
}

void Label::setRole(Role r)
{
    role = r;
    const qreal pt = font().pixelSize() * 72.0 / 96.0;
    setFont(r == Accent ? monoFont(pt) : uiFont(pt, font().weight()));
    update();
}

void Label::fit()
{
    if (fixed) return;
    const QFontMetrics m(font());
    resize(m.horizontalAdvance(text) + 4, m.height() + 2);
}

void Label::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    QRect r = rect();
    p.setPen(role == Accent ? theme().accent : role == Dim ? theme().dim : theme().text);
    p.drawText(r, align | Qt::TextSingleLine, text);
}

Hover::Hover(QWidget *parent) : QWidget(parent)
{
    setCursor(Qt::PointingHandCursor);
    anim.setDuration(120);
    anim.setEasingCurve(QEasingCurve::OutCubic);
    connect(&anim, &QVariantAnimation::valueChanged, this, [this](const QVariant &v) {
        progress = v.toReal();
        update();
    });
}

void Hover::animate(qreal to)
{
    anim.stop();
    anim.setStartValue(progress);
    anim.setEndValue(to);
    anim.start();
}

void Hover::mousePressEvent(QMouseEvent *e) { e->accept(); }

void Hover::mouseReleaseEvent(QMouseEvent *e)
{
    if (!rect().contains(e->position().toPoint())) return;
    // Copy first: the handler may rebuild the list this widget belongs to.
    auto fn = e->button() == Qt::LeftButton ? clicked : e->button() == Qt::RightButton ? rightClicked : nullptr;
    if (fn) fn();
}

Button::Button(const QString &t, QWidget *parent, const QRect &r, bool primary)
    : Hover(parent), text(t), primary(primary)
{
    setGeometry(r);
    setFont(uiFont(10));
}

void Button::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const QRectF card(0.5, 0.5, width() - 1, height() - 1);
    QColor border = hairline(theme().text, selected ? 0.0 : 0.14);
    QColor fill;
    if (primary) {
        border = theme().accent;
        fill = mix(theme().accent, theme().bg, 0.14);
    } else if (selected) {
        border = theme().accent;
        fill = theme().selFill;
    } else {
        fill = mix(theme().card, theme().accent, 0.10 * hover());
        border = hairline(mix(theme().text, theme().accent, 0.5 * hover()), 0.14 + 0.2 * hover());
    }
    p.setPen(QPen(border, 1));
    p.setBrush(fill);
    p.drawRoundedRect(card, 8, 8);
    p.setPen(primary ? theme().bg : theme().text);
    QRectF r = card;
    if (dot.isValid()) {
        p.save();
        p.setPen(Qt::NoPen);
        p.setBrush(dot);
        p.drawEllipse(QRectF(14, card.center().y() - 5, 10, 10));
        p.restore();
        r.adjust(32, 0, 0, 0);
    }
    p.drawText(r, (dot.isValid() ? Qt::AlignLeft | Qt::AlignVCenter : Qt::AlignCenter),
               QFontMetrics(font()).elidedText(text, Qt::ElideRight, int(r.width()) - 16));
}

void TabButton::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setFont(uiFont(10, active ? QFont::Medium : QFont::Normal));
    p.setPen(active ? theme().text : mix(theme().dim, theme().text, 0.5 + 0.5 * hover()));
    p.drawText(QRectF(0, 0, width(), height() - 3), Qt::AlignCenter, text);
    if (active) {
        p.setPen(Qt::NoPen);
        p.setBrush(theme().accent);
        p.drawRoundedRect(QRectF(width() / 2 - 14, height() - 3, 28, 2), 1, 1);
    }
}

void CaptionButton::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    p.setPen(QPen(mix(theme().dim, theme().text, hover()), 1.4, Qt::SolidLine, Qt::RoundCap));
    const qreal cx = width() / 2.0, cy = height() / 2.0, d = 6;
    if (close) {
        p.drawLine(QPointF(cx - d, cy - d), QPointF(cx + d, cy + d));
        p.drawLine(QPointF(cx - d, cy + d), QPointF(cx + d, cy - d));
    } else {
        p.drawLine(QPointF(cx - d, cy), QPointF(cx + d, cy));
    }
}

void Swatch::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const qreal d = 22, x = (width() - d) / 2, y = (height() - d) / 2;
    const QColor edge = mix(theme().dim, theme().accent, hover());
    if (add) {
        p.setPen(QPen(edge, 1.4, Qt::DashLine));
        p.drawEllipse(QRectF(x, y, d, d));
        p.setPen(QPen(mix(theme().dim, theme().text, hover()), 1.6, Qt::SolidLine, Qt::RoundCap));
        const qreal cx = x + d / 2, cy = y + d / 2;
        p.drawLine(QPointF(cx - 5, cy), QPointF(cx + 5, cy));
        p.drawLine(QPointF(cx, cy - 5), QPointF(cx, cy + 5));
        return;
    }
    p.setPen(Qt::NoPen);
    p.setBrush(color);
    p.drawEllipse(QRectF(x, y, d, d));
    const qreal pad = selected || hover() > 0.1 ? 3 : 0;
    p.setBrush(Qt::NoBrush);
    p.setPen(QPen(selected ? theme().text : edge, pad > 0 ? 1.6 : 1));
    p.drawEllipse(QRectF(x - pad, y - pad, d + pad * 2, d + pad * 2));
}

Toggle::Toggle(QWidget *parent, int x, int y, bool on) : Hover(parent), checked(on)
{
    setGeometry(x, y, 44, 24);
    clicked = [this] {
        checked = !checked;
        update();
        if (changed) changed(checked);
    };
}

void Toggle::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const QRectF r(0.5, 0.5, width() - 1, height() - 1);
    p.setPen(QPen(checked ? theme().accent : hairline(theme().text, 0.18 + 0.2 * hover()), 1));
    p.setBrush(checked ? theme().accent : mix(theme().card, theme().accent, 0.10 * hover()));
    p.drawRoundedRect(r, r.height() / 2, r.height() / 2);
    const qreal k = r.height() - 8;
    p.setPen(Qt::NoPen);
    p.setBrush(checked ? theme().bg : theme().dim);
    p.drawEllipse(QRectF(checked ? r.right() - k - 4 : r.x() + 4, r.y() + 4, k, k));
}

Slider::Slider(QWidget *parent, int min, int max, int value)
    : Hover(parent), min(min), max(max), current(qBound(min, value, max)) {}

void Slider::setValue(int v, bool notify)
{
    v = qBound(min, v, max);
    if (v == current) return;
    current = v;
    update();
    if (notify && changed) changed(v);
}

void Slider::fromMouse(qreal x)
{
    const qreal ratio = qBound(0.0, (x - 8) / qMax(1.0, width() - 16.0), 1.0);
    setValue(min + qRound(ratio * (max - min)), true);
}

void Slider::mousePressEvent(QMouseEvent *e)
{
    if (e->button() == Qt::LeftButton) fromMouse(e->position().x());
}

void Slider::mouseMoveEvent(QMouseEvent *e)
{
    if (e->buttons() & Qt::LeftButton) fromMouse(e->position().x());
}

void Slider::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const qreal left = 8, right = width() - 8, y = height() / 2.0;
    const qreal x = left + (right - left) * (current - min) / qreal(qMax(1, max - min));
    const QColor accent = mix(theme().accent, theme().text, 0.2 * hover());
    p.setPen(QPen(theme().track, 4, Qt::SolidLine, Qt::RoundCap));
    p.drawLine(QPointF(left, y), QPointF(right, y));
    p.setPen(QPen(accent, 4, Qt::SolidLine, Qt::RoundCap));
    p.drawLine(QPointF(left, y), QPointF(x, y));
    p.setPen(Qt::NoPen);
    p.setBrush(theme().bg);
    p.drawEllipse(QPointF(x, y), 7, 7);
    p.setPen(QPen(accent, 1.4));
    p.drawEllipse(QPointF(x, y), 7, 7);
}

void Tile::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const QRectF card(0.5, 0.5, width() - 1, height() - 1);
    p.setPen(QPen(selected ? theme().accent : hairline(theme().text, 0.14 + 0.2 * hover()), 1));
    p.setBrush(selected ? theme().selFill : mix(theme().card, theme().accent, 0.10 * hover()));
    p.drawRoundedRect(card, 10, 10);
    p.setPen(Qt::NoPen);
    p.setBrush(theme().accent);
    if (selected) p.drawEllipse(QRectF(width() - 15, 9, 6, 6));
    if (favorite) {
        p.setBrush(mix(theme().dim, theme().text, 0.3));
        p.drawEllipse(QRectF(9, 9, 6, 6));
    }
    drawReticle(p, width() / 2.0, 24, preset.style, qMin(preset.size * 0.72, 16.0),
                qMax(1.2, preset.thickness * 0.8), preset.gap * 0.65, color, 100);
    p.setFont(uiFont(9));
    p.setPen(selected ? theme().text : mix(theme().dim, theme().text, hover()));
    const QString name = QFontMetrics(p.font()).elidedText(QString::fromUtf8(preset.name), Qt::ElideRight, width() - 12);
    p.drawText(QRectF(0, 40, width(), 16), Qt::AlignCenter, name);
}

void Card::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    p.setPen(QPen(hairline(theme().text, 0.10), 1));
    p.setBrush(theme().card);
    p.drawRoundedRect(QRectF(0.5, 0.5, width() - 1, height() - 1), 12, 12);
}

// The product's moment: the reticle live over a quiet scene, framed like a viewfinder.
void Preview::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const Theme &t = theme();
    const QRectF r(0.5, 0.5, width() - 1, height() - 1);
    p.setClipRect(r);
    const qreal horizon = height() * 0.62;
    QLinearGradient sky(0, 0, 0, horizon);
    sky.setColorAt(0, t.light ? QColor(214, 218, 224) : QColor(25, 28, 32));
    sky.setColorAt(1, t.light ? QColor(196, 201, 208) : QColor(30, 33, 38));
    p.fillRect(QRectF(0, 0, width(), horizon), sky);
    QLinearGradient ground(0, horizon, 0, height());
    ground.setColorAt(0, t.light ? QColor(180, 185, 192) : QColor(24, 26, 30));
    ground.setColorAt(1, t.light ? QColor(160, 166, 174) : QColor(19, 21, 24));
    p.fillRect(QRectF(0, horizon, width(), height() - horizon), ground);
    p.setPen(QPen(t.light ? QColor(120, 126, 134, 70) : QColor(255, 255, 255, 14), 1));
    p.drawLine(QPointF(0, horizon + 0.5), QPointF(width(), horizon + 0.5));
    // Faint grid, like a scope glass.
    p.setPen(QPen(t.light ? QColor(120, 126, 134, 40) : QColor(255, 255, 255, 12), 1));
    for (int i = 1; i < 6; ++i) p.drawLine(QPointF(width() * i / 6.0, 0), QPointF(width() * i / 6.0, height()));
    if (!settings.hasSelection) {
        p.setPen(t.dim);
        p.drawText(rect().adjusted(0, height() / 2 + 14, 0, 0), Qt::AlignHCenter | Qt::AlignTop, "Прицел не выбран");
        return;
    }
    drawReticle(p, width() / 2.0, height() / 2.0, settings.style, settings.effectiveSize(), settings.thickness,
                settings.gap, QColor::fromRgba(QRgb(settings.color)), settings.opacity, settings.customGrid);
    // Signature: viewfinder corner ticks.
    const qreal m = 10, len = 12;
    p.setPen(QPen(mix(t.dim, t.text, 0.35), 1.4, Qt::SolidLine, Qt::RoundCap));
    p.drawLine(QPointF(m, m), QPointF(m + len, m));
    p.drawLine(QPointF(m, m), QPointF(m, m + len));
    p.drawLine(QPointF(width() - m, m), QPointF(width() - m - len, m));
    p.drawLine(QPointF(width() - m, m), QPointF(width() - m, m + len));
    p.drawLine(QPointF(m, height() - m), QPointF(m + len, height() - m));
    p.drawLine(QPointF(m, height() - m), QPointF(m, height() - m - len));
    p.drawLine(QPointF(width() - m, height() - m), QPointF(width() - m - len, height() - m));
    p.drawLine(QPointF(width() - m, height() - m), QPointF(width() - m, height() - m - len));
}

PixelGrid::PixelGrid(QWidget *parent) : QWidget(parent) { setCursor(Qt::CrossCursor); }

void PixelGrid::paintAt(QMouseEvent *e)
{
    const bool left = e->buttons() & Qt::LeftButton;
    if (!left && !(e->buttons() & Qt::RightButton)) return;
    const int x = int(std::floor(e->position().x() * GridN / width()));
    const int y = int(std::floor(e->position().y() * GridN / height()));
    if (x < 0 || y < 0 || x >= GridN || y >= GridN) return;
    const QString before = cells;
    const QChar v = left ? '1' : '0';
    auto set = [&](int a, int b) { cells[b * GridN + a] = v; };
    set(x, y);
    if (symmetry) {
        set(GridN - 1 - x, y);
        set(x, GridN - 1 - y);
        set(GridN - 1 - x, GridN - 1 - y);
    }
    if (cells == before) return;
    update();
    if (changed) changed();
}

void PixelGrid::paintEvent(QPaintEvent *)
{
    QPainter p(this);
    p.setRenderHint(QPainter::Antialiasing);
    const QRectF r(0.5, 0.5, width() - 1, height() - 1);
    p.setClipRect(r);
    p.setBrush(theme().light ? QColor(30, 32, 36) : QColor(17, 18, 20));
    p.setPen(Qt::NoPen);
    p.drawRect(rect());
    const qreal cw = width() / qreal(GridN), ch = height() / qreal(GridN);
    p.setPen(QPen(theme().light ? QColor(255, 255, 255, 18) : QColor(255, 255, 255, 24), 1));
    for (int i = 1; i < GridN; ++i) {
        p.drawLine(QPointF(i * cw, 0), QPointF(i * cw, height()));
        p.drawLine(QPointF(0, i * ch), QPointF(width(), i * ch));
    }
    for (int y = 0; y < GridN; ++y)
        for (int x = 0; x < GridN; ++x)
            if (cells[y * GridN + x] == '1') p.fillRect(QRectF(x * cw + 1, y * ch + 1, cw - 1, ch - 1), theme().accent);
    p.setPen(QPen(mix(theme().dim, theme().accent, 0.6), 1.4));
    p.drawRect(QRectF(GridN / 2 * cw, GridN / 2 * ch, cw, ch));
    p.setPen(Qt::NoPen);
}