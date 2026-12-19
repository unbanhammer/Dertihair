// Animated background: dots and lines that scatter away from the mouse.
#pragma once
#include <QColor>
#include <QPointF>
#include <QVector>
class QPainter;

class ParticleField
{
public:
    ParticleField(int w, int h);
    void step(QPointF mouse);
    void shake(QPointF windowDelta);
    void draw(QPainter &p, const QColor &color) const;

private:
    struct Dot { qreal x, y, vx, vy, bx, by; };
    QVector<Dot> dots;
    qreal width, height;
};
