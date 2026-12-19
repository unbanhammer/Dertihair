#include "x11.h"
#include <QGuiApplication>
#include <QScreen>
#include <cmath>
#include <cstdlib>
#include <xcb/xcb.h>

namespace {

xcb_connection_t *conn()
{
    if (auto *x = qApp->nativeInterface<QNativeInterface::QX11Application>()) return x->connection();
    return nullptr;
}

xcb_atom_t atom(const char *name)
{
    auto *r = xcb_intern_atom_reply(conn(), xcb_intern_atom(conn(), 0, uint16_t(qstrlen(name)), name), nullptr);
    const xcb_atom_t a = r ? r->atom : xcb_atom_t(XCB_ATOM_NONE);
    free(r);
    return a;
}

QVector<uint32_t> property(xcb_window_t w, xcb_atom_t prop)
{
    QVector<uint32_t> out;
    auto *r = xcb_get_property_reply(conn(), xcb_get_property(conn(), 0, w, prop, XCB_GET_PROPERTY_TYPE_ANY, 0, 64), nullptr);
    if (r && r->format == 32) {
        const auto *v = static_cast<const uint32_t *>(xcb_get_property_value(r));
        for (int i = 0; i < xcb_get_property_value_length(r) / 4; ++i) out << v[i];
    }
    free(r);
    return out;
}

} // namespace

bool x11::active() { return conn() != nullptr; }

bool x11::composited()
{
    if (!conn()) return true;
    static const xcb_atom_t selection = atom("_NET_WM_CM_S0");
    auto *r = xcb_get_selection_owner_reply(conn(), xcb_get_selection_owner(conn(), selection), nullptr);
    const bool owned = r && r->owner != XCB_WINDOW_NONE;
    free(r);
    return owned;
}

QScreen *x11::fullscreenScreen()
{
    if (!conn()) return nullptr;
    static const xcb_atom_t activeAtom = atom("_NET_ACTIVE_WINDOW"), stateAtom = atom("_NET_WM_STATE"),
                            fullAtom = atom("_NET_WM_STATE_FULLSCREEN");
    const xcb_window_t root = xcb_setup_roots_iterator(xcb_get_setup(conn())).data->root;
    const auto act = property(root, activeAtom);
    if (act.isEmpty() || !act[0] || !property(act[0], stateAtom).contains(fullAtom)) return nullptr;

    auto *geo = xcb_get_geometry_reply(conn(), xcb_get_geometry(conn(), act[0]), nullptr);
    if (!geo) return nullptr;
    const int w = geo->width, h = geo->height;
    free(geo);
    auto *pos = xcb_translate_coordinates_reply(conn(), xcb_translate_coordinates(conn(), act[0], root, 0, 0), nullptr);
    if (!pos) return nullptr;
    const QPoint centre(pos->dst_x + w / 2, pos->dst_y + h / 2);
    free(pos);

    // X11 coordinates are physical pixels; a screen's origin is native, its size is scaled.
    for (QScreen *s : QGuiApplication::screens()) {
        const QRect g = s->geometry();
        const qreal dpr = s->devicePixelRatio();
        if (QRect(g.topLeft(), QSize(std::lround(g.width() * dpr), std::lround(g.height() * dpr))).contains(centre))
            return s;
    }
    return nullptr;
}
