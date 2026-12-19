#include "reticle.h"
#include <QDir>
#include <QFile>
#include <QFileInfo>
#include <QPainter>
#include <QPainterPath>
#include <QSaveFile>
#include <QStandardPaths>
#include <QUrl>
#include <cmath>

static const char *const StyleNames[] = {"Dot", "Ring", "Cross", "CrossDot", "Square", "Diamond",
                                         "TShape", "Ticks", "CircleCross", "XCross", "YShape", "Custom"};

QString styleName(ReticleStyle s) { return QString::fromLatin1(StyleNames[int(s)]); }

std::optional<ReticleStyle> styleFromName(const QString &s)
{
    for (int i = 0; i < 12; ++i)
        if (s == QLatin1String(StyleNames[i])) return ReticleStyle(i);
    return std::nullopt;
}

QString defaultGrid()
{
    QString g(GridN * GridN, QLatin1Char('0'));
    const int c = GridN / 2;
    for (int i = 0; i < GridN; ++i)
        if (std::abs(i - c) <= 5) g[c * GridN + i] = g[i * GridN + c] = QLatin1Char('1');
    return g;
}

// ───────────── settings file: same key=value format as the Windows version ─────────────

QString Settings::path()
{
    return QStandardPaths::writableLocation(QStandardPaths::GenericConfigLocation)
           + QStringLiteral("/Dertihair/settings.ini");
}

static QString enc(const QString &s) { return QString::fromLatin1(QUrl::toPercentEncoding(s)); }
static QString dec(const QString &s) { return QUrl::fromPercentEncoding(s.toUtf8()); }

static int num(const QString &s, int fallback)
{
    bool ok = false;
    const int v = s.toInt(&ok);
    return ok ? v : fallback;
}

static StyleParams params(const QStringList &f)
{
    return {qBound(2, num(f[0], 9), 36), qBound(1, num(f[1], 2), 8), qBound(0, num(f[2], 5), 24)};
}

void Settings::load(const QString &file)
{
    QFile in(file);
    if (!in.open(QIODevice::ReadOnly)) return;  // first launch: keep the defaults
    QString text = QString::fromUtf8(in.readAll());
    if (text.startsWith(QChar(0xFEFF))) text.remove(0, 1);

    auto boolean = [](const QString &v, bool &out) {
        if (!v.compare(QLatin1String("true"), Qt::CaseInsensitive)) out = true;
        else if (!v.compare(QLatin1String("false"), Qt::CaseInsensitive)) out = false;
    };

    for (const QString &raw : text.split(QLatin1Char('\n'))) {
        const int eq = raw.indexOf(QLatin1Char('='));
        if (eq <= 0) continue;
        const QString key = raw.left(eq).trimmed();
        const QString val = raw.mid(eq + 1).trimmed();

        if (key == "Style") { if (auto s = styleFromName(val)) style = *s; }
        else if (key == "Size") size = qBound(2, num(val, size), 36);
        else if (key == "Thickness") thickness = qBound(1, num(val, thickness), 8);
        else if (key == "Gap") gap = qBound(0, num(val, gap), 24);
        else if (key == "Opacity") opacity = qBound(10, num(val, opacity), 100);
        else if (key == "ColorArgb") color = num(val, color);
        else if (key == "HasSelection") boolean(val, hasSelection);
        else if (key == "CustomScale") customScale = qBound(1, num(val, customScale), 8);
        else if (key == "CustomGrid") { if (val.size() == GridN * GridN) customGrid = val; }
        else if (key == "ThemeName") theme = val;
        else if (key == "CloseToTray") boolean(val, closeToTray);
        else if (key == "AnimatedBackground") boolean(val, animatedBackground);
        else if (key == "Monitor") monitor = val;
        else if (key == "Favorites") {
            for (const QString &f : val.split(',', Qt::SkipEmptyParts)) favorites << dec(f);
        } else if (key == "CustomColors") {
            for (const QString &c : val.split(',', Qt::SkipEmptyParts))
                if (customColors.size() < 9) customColors << num(c, 0);
        } else if (key == "PerPreset") {
            for (const QString &entry : val.split(';', Qt::SkipEmptyParts)) {
                const QStringList f = entry.split('=');
                if (f.size() == 2 && f[1].split(',').size() == 3) perPreset[dec(f[0])] = params(f[1].split(','));
            }
        } else if (key == "Profiles") {
            for (const QString &entry : val.split(';', Qt::SkipEmptyParts)) {
                const QStringList f = entry.split(',');
                if (f.size() < 9) continue;
                profiles << Profile{dec(f[0]), styleFromName(f[1]).value_or(ReticleStyle::CrossDot),
                                    num(f[2], 9), num(f[3], 2), num(f[4], 5), num(f[5], 100),
                                    num(f[6], -1), num(f[7], 2), f[8]};
            }
        } else if (key.startsWith("PerStyle.")) {
            const auto s = styleFromName(key.mid(9));
            if (s && val.split(',').size() == 3) perStyle[*s] = params(val.split(','));
        }
    }
}

bool Settings::save(const QString &file) const
{
    QDir().mkpath(QFileInfo(file).absolutePath());
    auto b = [](bool v) { return v ? QStringLiteral("true") : QStringLiteral("false"); };
    auto triple = [](const StyleParams &p) { return QStringLiteral("%1,%2,%3").arg(p.size).arg(p.thickness).arg(p.gap); };

    QStringList fav, per, prof, colors;
    for (const QString &f : favorites) fav << enc(f);
    for (auto it = perPreset.cbegin(); it != perPreset.cend(); ++it) per << enc(it.key()) + '=' + triple(it.value());
    for (const Profile &p : profiles)
        prof << QStringList{enc(p.name), styleName(p.style), QString::number(p.size), QString::number(p.thickness),
                            QString::number(p.gap), QString::number(p.opacity), QString::number(p.color),
                            QString::number(p.customScale), p.customGrid}.join(',');
    for (int c : customColors) colors << QString::number(c);

    QStringList lines{
        "Style=" + styleName(style), "Size=" + QString::number(size), "Thickness=" + QString::number(thickness),
        "Gap=" + QString::number(gap), "Opacity=" + QString::number(opacity), "ColorArgb=" + QString::number(color),
        "CustomScale=" + QString::number(customScale), "CustomGrid=" + customGrid, "ThemeName=" + theme,
        "CloseToTray=" + b(closeToTray), "AnimatedBackground=" + b(animatedBackground),
        "Favorites=" + fav.join(','), "PerPreset=" + per.join(';'), "Profiles=" + prof.join(';'),
        "CustomColors=" + colors.join(','), "HasSelection=" + b(hasSelection), "Monitor=" + monitor};
    for (auto it = perStyle.cbegin(); it != perStyle.cend(); ++it)
        lines << "PerStyle." + styleName(it.key()) + '=' + triple(it.value());

    QSaveFile out(file);        // atomic replace
    if (!out.open(QIODevice::WriteOnly)) return false;
    out.write((lines.join('\n') + '\n').toUtf8());
    return out.commit();
}

// ───────────────────────────── drawing ─────────────────────────────

void drawReticle(QPainter &p, qreal cx, qreal cy, ReticleStyle style, qreal size, qreal thickness,
                 qreal gap, QColor color, int opacity, const QString &grid)
{
    color.setAlpha(qBound(10, opacity, 100) * 255 / 100);
    const QPen pen(color, qMax(0.5, thickness), Qt::SolidLine, Qt::RoundCap, Qt::RoundJoin);

    p.save();
    p.setRenderHint(QPainter::Antialiasing);
    p.setPen(pen);
    p.setBrush(Qt::NoBrush);

    const qreal half = size / 2;
    auto fillEllipse = [&](qreal d) {
        p.setPen(Qt::NoPen);
        p.setBrush(color);
        p.drawEllipse(QRectF(cx - d / 2, cy - d / 2, d, d));
    };
    auto line = [&](qreal x1, qreal y1, qreal x2, qreal y2) { p.drawLine(QPointF(x1, y1), QPointF(x2, y2)); };
    auto arms = [&] {
        const qreal end = gap + size;
        line(cx, cy - gap, cx, cy - end);
        line(cx, cy + gap, cx, cy + end);
        line(cx - gap, cy, cx - end, cy);
        line(cx + gap, cy, cx + end, cy);
    };

    switch (style) {
    case ReticleStyle::Dot: fillEllipse(size); break;
    case ReticleStyle::Ring: p.drawEllipse(QRectF(cx - half, cy - half, size, size)); break;
    case ReticleStyle::Cross: arms(); break;
    case ReticleStyle::CrossDot: arms(); fillEllipse(qMax(thickness * 1.6, 2.2)); break;
    case ReticleStyle::Square: p.drawRect(QRectF(cx - half, cy - half, size, size)); break;
    case ReticleStyle::Diamond:
        p.drawPolygon(QPolygonF{{cx, cy - half}, {cx + half, cy}, {cx, cy + half}, {cx - half, cy}});
        break;
    case ReticleStyle::TShape: {
        const qreal end = gap + size;
        line(cx - gap, cy, cx - end, cy);
        line(cx + gap, cy, cx + end, cy);
        line(cx, cy + gap, cx, cy + end);
        break;
    }
    case ReticleStyle::Ticks: {
        const qreal in = gap + size * 0.12, out = in + size * 0.72;
        line(cx, cy - in, cx, cy - out);
        line(cx, cy + in, cx, cy + out);
        line(cx - in, cy, cx - out, cy);
        line(cx + in, cy, cx + out, cy);
        break;
    }
    case ReticleStyle::CircleCross: {
        const qreal ring = size * 1.1, r = ring / 2;
        p.drawEllipse(QRectF(cx - r, cy - r, ring, ring));
        line(cx, cy - r - size * 0.25, cx, cy - r + 1);
        line(cx, cy + r - 1, cx, cy + r + size * 0.25);
        line(cx - r - size * 0.25, cy, cx - r + 1, cy);
        line(cx + r - 1, cy, cx + r + size * 0.25, cy);
        break;
    }
    case ReticleStyle::XCross: {
        const qreal a = gap * 0.7071068, b = (gap + size) * 0.7071068;
        line(cx - a, cy - a, cx - b, cy - b);
        line(cx + a, cy - a, cx + b, cy - b);
        line(cx - a, cy + a, cx - b, cy + b);
        line(cx + a, cy + a, cx + b, cy + b);
        break;
    }
    case ReticleStyle::YShape: {
        const qreal a = gap * 0.866, b = (gap + size) * 0.866, ay = gap * 0.5, by = (gap + size) * 0.5;
        line(cx, cy - gap, cx, cy - gap - size);
        line(cx - a, cy + ay, cx - b, cy + by);
        line(cx + a, cy + ay, cx + b, cy + by);
        break;
    }
    case ReticleStyle::Custom: {
        if (grid.size() < GridN * GridN) break;
        p.setRenderHint(QPainter::Antialiasing, false);
        const qreal cell = qMax(1.0, std::round(size));
        const qreal x0 = std::round(cx - GridN * cell / 2), y0 = std::round(cy - GridN * cell / 2);
        for (int y = 0; y < GridN; ++y)
            for (int x = 0; x < GridN; ++x)
                if (grid[y * GridN + x] == '1') p.fillRect(QRectF(x0 + x * cell, y0 + y * cell, cell, cell), color);
        break;
    }
    }
    p.restore();
}

// ───────────────────────────── themes ─────────────────────────────

const QVector<Theme> &themes()
{
    static const QVector<Theme> all = [] {
        // Cool graphite ramp for the dark themes; the accent is the only hue on the chrome.
        auto s24 = [](const QString &name, QColor accent) {
            return Theme{name, {23, 25, 28}, {28, 31, 35}, {44, 48, 53}, {33, 36, 40}, accent, {232, 234, 237},
                         {160, 166, 173}, {42, 46, 51}, {38, 42, 47}, {120, 126, 133}, false};
        };
        return QVector<Theme>{
            s24("Чёрная", {217, 164, 65}), s24("Синяя", {111, 163, 192}),
            s24("Зелёная", {110, 175, 141}), s24("Красная", {212, 125, 106}),
            Theme{"Светлая", {242, 243, 245}, {251, 251, 252}, {205, 209, 214}, {228, 230, 234}, {140, 94, 0},
                  {27, 30, 34}, {92, 100, 108}, {216, 220, 224}, {236, 238, 240}, {110, 116, 124}, true}};
    }();
    return all;
}

static int currentTheme = 0;
const Theme &theme() { return themes()[currentTheme]; }

void applyTheme(const QString &name)
{
    currentTheme = 0;
    for (int i = 0; i < themes().size(); ++i)
        if (themes()[i].name == name) currentTheme = i;
}
