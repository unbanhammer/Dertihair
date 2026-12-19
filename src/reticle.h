// Reticle model, drawing, themes and the settings file. Port of Reticle.cs + SettingsStore.cs.
#pragma once
#include <QColor>
#include <QMap>
#include <QString>
#include <QStringList>
#include <QVector>
#include <optional>

class QPainter;

enum class ReticleStyle { Dot, Ring, Cross, CrossDot, Square, Diamond, TShape, Ticks, CircleCross, XCross, YShape, Custom };

QString styleName(ReticleStyle s);
std::optional<ReticleStyle> styleFromName(const QString &s);

struct ReticlePreset { const char *name; ReticleStyle style; int size, thickness, gap; };
struct StyleParams { int size = 9, thickness = 2, gap = 5; };

constexpr int GridN = 21;
QString defaultGrid();

struct Profile {
    QString name;
    ReticleStyle style = ReticleStyle::CrossDot;
    int size = 9, thickness = 2, gap = 5, opacity = 100, color = -1, customScale = 2;
    QString customGrid;
};

struct Settings {
    ReticleStyle style = ReticleStyle::CrossDot;
    int size = 9, thickness = 2, gap = 5, opacity = 100;
    int color = -1;                 // signed ARGB, same as .NET Color.ToArgb()
    bool hasSelection = true;
    QVector<int> customColors;
    QString customGrid = defaultGrid();
    int customScale = 2;
    QVector<Profile> profiles;
    QStringList favorites;
    QMap<QString, StyleParams> perPreset;
    QMap<ReticleStyle, StyleParams> perStyle;
    QString theme = QStringLiteral("Чёрная");
    bool closeToTray = true;
    bool animatedBackground = false;
    QString monitor;                // Linux only: empty = automatic

    float effectiveSize() const { return style == ReticleStyle::Custom ? float(customScale) : float(size); }

    static QString path();
    void load(const QString &file);
    bool save(const QString &file) const;
};

void drawReticle(QPainter &p, qreal cx, qreal cy, ReticleStyle style, qreal size, qreal thickness,
                 qreal gap, QColor color, int opacity, const QString &grid = QString());

struct Theme { QString name; QColor bg, card, border, borderSoft, accent, text, dim, track, selFill, line; bool light; };
const QVector<Theme> &themes();
const Theme &theme();
void applyTheme(const QString &name);
