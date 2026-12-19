#include "particles.h"
#include <QPainter>
#include <QRandomGenerator>
#include <cmath>

static constexpr qreal Repel = 130;

// Quiet field: a few slow dots, no link web. The window stays a tool, not a screensaver.
ParticleField::ParticleField(int w, int h) : width(w), height(h)
{
    auto *r = QRandomGenerator::global();
    for (int i = 0, n = qBound(24, w * h / 16000, 48); i < n; ++i) {
        const qreal angle = r->generateDouble() * 2 * M_PI, speed = 0.06 + r->generateDouble() * 0.08;
        const qreal bx = std::cos(angle) * speed, by = std::sin(angle) * speed;
        dots << Dot{r->generateDouble() * w, r->generateDouble() * h, bx, by, bx, by};
    }
}

void ParticleField::shake(QPointF d)
{
    for (Dot &p : dots) {
        p.vx -= d.x() * 0.12 * (0.7 + 0.6 * (p.bx > 0 ? 1 : 0.8));
        p.vy -= d.y() * 0.12 * (0.7 + 0.6 * (p.by > 0 ? 1 : 0.8));
    }
}

void ParticleField::step(QPointF mouse)
{
    for (Dot &d : dots) {
        qreal dx = d.x - mouse.x(), dy = d.y - mouse.y(), dist = std::hypot(dx, dy);
        if (dist < Repel) {
            if (dist < 1) { dx = 1; dy = 0; dist = 1; }
            const qreal k = 1 - dist / Repel, push = k * k * 0.5;
            d.vx += dx / dist * push;
            d.vy += dy / dist * push;
        }
        d.vx += (d.bx - d.vx) * 0.02;
        d.vy += (d.by - d.vy) * 0.02;
        const qreal speed = std::hypot(d.vx, d.vy);
        if (speed > 3) { d.vx *= 3 / speed; d.vy *= 3 / speed; }
        d.x += d.vx;
        d.y += d.vy;
        if (d.x < 0) { d.x = 0; d.vx = std::abs(d.vx); d.bx = std::abs(d.bx); }
        else if (d.x > width) { d.x = width; d.vx = -std::abs(d.vx); d.bx = -std::abs(d.bx); }
        if (d.y < 0) { d.y = 0; d.vy = std::abs(d.vy); d.by = std::abs(d.by); }
        else if (d.y > height) { d.y = height; d.vy = -std::abs(d.vy); d.by = -std::abs(d.by); }
    }
}

void ParticleField::draw(QPainter &p, const QColor &color) const
{
    p.save();
    p.setRenderHint(QPainter::Antialiasing);
    QColor c = color;
    c.setAlpha(80);
    p.setPen(Qt::NoPen);
    p.setBrush(c);
    for (const Dot &d : dots) p.drawEllipse(QPointF(d.x, d.y), 1.2, 1.2);
    p.restore();
}