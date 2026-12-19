// Hand-painted controls. Port of Controls.cs. They read theme() on every paint.
#pragma once
#include "reticle.h"
#include <QPainter>
#include <QVariantAnimation>
#include <QWidget>
#include <functional>

QFont uiFont(qreal pt, QFont::Weight weight = QFont::Normal);
QFont monoFont(qreal pt);
QColor mix(const QColor &a, const QColor &b, qreal t);

class Label : public QWidget
{
public:
    enum Role { Dim, Normal, Accent };
    Label(const QString &text, QWidget *parent, int x, int y, qreal pt = 10, QFont::Weight weight = QFont::Normal,
          Role role = Dim);
    void setText(const QString &t);
    void setRole(Role r);
    void setBox(const QRect &r, Qt::Alignment a) { setGeometry(r); align = a; fixed = true; }

protected:
    void paintEvent(QPaintEvent *) override;

private:
    void fit();
    QString text;
    Role role;
    Qt::Alignment align = Qt::AlignLeft | Qt::AlignTop;
    bool fixed = false;
};

// Base for everything clickable: hairline hover tint, left and right clicks.
class Hover : public QWidget
{
public:
    explicit Hover(QWidget *parent);
    std::function<void()> clicked, rightClicked;

protected:
    qreal hover() const { return progress; }
    void enterEvent(QEnterEvent *) override { animate(1); }
    void leaveEvent(QEvent *) override { animate(0); }
    void hideEvent(QHideEvent *) override { anim.stop(); progress = 0; }
    void mousePressEvent(QMouseEvent *e) override;
    void mouseReleaseEvent(QMouseEvent *e) override;

private:
    void animate(qreal to);
    QVariantAnimation anim;
    qreal progress = 0;
};

class Button : public Hover
{
public:
    Button(const QString &text, QWidget *parent, const QRect &r, bool primary = false);
    QString text;
    QColor dot;
    bool selected = false, primary = false;

protected:
    void paintEvent(QPaintEvent *) override;
};

class TabButton : public Hover
{
public:
    TabButton(const QString &text, QWidget *parent) : Hover(parent), text(text) {}
    QString text;
    bool active = false;

protected:
    void paintEvent(QPaintEvent *) override;
};

class CaptionButton : public Hover
{
public:
    CaptionButton(bool close, QWidget *parent) : Hover(parent), close(close) {}

protected:
    void paintEvent(QPaintEvent *) override;

private:
    bool close;
};

class Swatch : public Hover
{
public:
    Swatch(QWidget *parent, QColor c, bool add = false) : Hover(parent), color(c), add(add) {}
    QColor color;
    bool add, selected = false;

protected:
    void paintEvent(QPaintEvent *) override;
};

class Toggle : public Hover
{
public:
    Toggle(QWidget *parent, int x, int y, bool on);
    std::function<void(bool)> changed;

protected:
    void paintEvent(QPaintEvent *) override;

private:
    bool checked;
};

class Slider : public Hover
{
public:
    Slider(QWidget *parent, int min, int max, int value);
    void setValue(int v, bool notify = false);
    int value() const { return current; }
    std::function<void(int)> changed;

protected:
    void paintEvent(QPaintEvent *) override;
    void mousePressEvent(QMouseEvent *e) override;
    void mouseMoveEvent(QMouseEvent *e) override;

private:
    void fromMouse(qreal x);
    int min, max, current;
};

class Tile : public Hover
{
public:
    Tile(const ReticlePreset &p, QWidget *parent) : Hover(parent), preset(p) {}
    ReticlePreset preset;
    QColor color = Qt::white;
    bool selected = false, favorite = false;

protected:
    void paintEvent(QPaintEvent *) override;
};

class Card : public QWidget
{
public:
    Card(QWidget *parent, int x, int y, int w, int h) : QWidget(parent) { setGeometry(x, y, w, h); }

protected:
    void paintEvent(QPaintEvent *) override;
};

class Preview : public QWidget
{
public:
    Preview(const Settings &s, QWidget *parent) : QWidget(parent), settings(s) {}

protected:
    void paintEvent(QPaintEvent *) override;

private:
    const Settings &settings;
};

class PixelGrid : public QWidget
{
public:
    explicit PixelGrid(QWidget *parent);
    QString cells = QString(GridN * GridN, QLatin1Char('0'));
    bool symmetry = false;
    std::function<void()> changed;

protected:
    void paintEvent(QPaintEvent *) override;
    void mousePressEvent(QMouseEvent *e) override { paintAt(e); }
    void mouseMoveEvent(QMouseEvent *e) override { paintAt(e); }

private:
    void paintAt(QMouseEvent *e);
};