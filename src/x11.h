// The few X11 queries Qt has no API for. All are no-ops on Wayland.
#pragma once
class QScreen;

namespace x11 {
bool active();
bool composited();
QScreen *fullscreenScreen();   // screen covered by the focused full-screen window, or nullptr
}
