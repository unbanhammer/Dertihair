#include "mainwindow.h"
#include <QApplication>
#include <QDir>
#include <QIcon>
#include <QLocalServer>
#include <QLocalSocket>
#include <QLockFile>
#include <QStandardPaths>
#include <cstdio>
#include <cstring>

int main(int argc, char **argv)
{
    // GNOME has no layer-shell, and a build without it cannot place a Wayland window: go through XWayland.
#ifndef Q_OS_WIN
    bool needX = qEnvironmentVariable("XDG_CURRENT_DESKTOP").contains("GNOME", Qt::CaseInsensitive);
#ifndef HAVE_LAYERSHELL
    needX = true;
#endif
    if (needX && qEnvironmentVariableIsSet("WAYLAND_DISPLAY") && qEnvironmentVariableIsSet("DISPLAY")
        && !qEnvironmentVariableIsSet("QT_QPA_PLATFORM"))
        qputenv("QT_QPA_PLATFORM", "xcb");
#endif

    for (int i = 1; i < argc; ++i)
        if (!std::strcmp(argv[i], "--help") || !std::strcmp(argv[i], "-h")) {
            std::puts("dertihair [--tray | --quit]\n  --tray  запустить свёрнутым\n  --quit  закрыть запущенную копию");
            return 0;
        }

    QApplication app(argc, argv);
    app.setApplicationName("dertihair");
    app.setDesktopFileName("dertihair");
    app.setQuitOnLastWindowClosed(false);
    QIcon icon = QIcon::fromTheme("dertihair");
    if (icon.isNull()) icon = QIcon(":/dertihair.png");
    app.setWindowIcon(icon);

    // Single instance: a second launch just asks the running one to show its window.
    QString dir = QStandardPaths::writableLocation(QStandardPaths::RuntimeLocation);
    if (dir.isEmpty()) dir = QDir::tempPath();
#ifdef Q_OS_WIN
    const QString socketName = QStringLiteral("dertihair");   // именованный канал, без пути
#else
    const QString socketName =
        dir + "/dertihair-" + qEnvironmentVariable("WAYLAND_DISPLAY", qEnvironmentVariable("DISPLAY")).replace('/', '_');
#endif
    QLockFile lock(socketName + ".lock");
    lock.setStaleLockTime(0);
    const bool quitRequest = app.arguments().contains("--quit");
    if (!lock.tryLock()) {
        QLocalSocket s;
        s.connectToServer(socketName);
        if (!s.waitForConnected(1000)) return 1;
        s.write(quitRequest ? "quit" : "show");
        s.waitForBytesWritten(1000);
        return 0;
    }
    if (quitRequest) return 0;

    QLocalServer::removeServer(socketName);
    QLocalServer server;
    server.setSocketOptions(QLocalServer::UserAccessOption);
    server.listen(socketName);

    MainWindow window;
    QObject::connect(&server, &QLocalServer::newConnection, &window, [&] {
        QLocalSocket *s = server.nextPendingConnection();
        QObject::connect(s, &QLocalSocket::readyRead, &window, [s, &window] {
            const QByteArray cmd = s->readAll();
            if (cmd == "quit") window.quit();
            else window.showFromTray();
        });
        QObject::connect(s, &QLocalSocket::disconnected, s, &QObject::deleteLater);
    });
    if (!app.arguments().contains("--tray")) window.showFromTray();
    return app.exec();
}
