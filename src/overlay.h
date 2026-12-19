// The click-through reticle window. Replaces DotOverlay.cs.
#pragma once
#include "reticle.h"
#include <QTimer>
#include <QWidget>

class Overlay : public QWidget
{
public:
    Overlay();
    void apply(const Settings &s);

protected:
    void paintEvent(QPaintEvent *) override;

private:
    void start();
    void place();
    void watch();
    void updateMask();
    QScreen *targetScreen() const;

    Settings settings;
    QTimer timer;
    bool layerShell = false;
    bool wantsActiveScreen = true;
    bool started = false;
};
