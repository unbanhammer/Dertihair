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

#ifdef Q_OS_WIN
#include <windows.h>

// Если exe падает или молча выходит до окна, последние строки лежат в
// %AppData%\Dertihair\crash.log - по ним видно, на каком шаге всё встало.
static QString crashLogPath()
{
    const QString dir = QStandardPaths::writableLocation(QStandardPaths::GenericConfigLocation) + "/Dertihair";
    QDir().mkpath(dir);
    return dir + "/crash.log";
}

static void logStage(const char *stage)
{
    FILE *f = std::fopen(crashLogPath().toLocal8Bit().constData(), "a");
    if (!f) return;
    std::fprintf(f, "%s\n", stage);
    std::fclose(f);
}

static LONG WINAPI crashFilter(EXCEPTION_POINTERS *e)
{
    FILE *f = std::fopen(crashLogPath().toLocal8Bit().constData(), "a");
    if (f) {
        std::fprintf(f, "CRASH code=0x%08lX address=%p\n",
                     static_cast<unsigned long>(e->ExceptionRecord->ExceptionCode),
                     e->ExceptionRecord->ExceptionAddress);
        std::fclose(f);
    }
    return EXCEPTION_CONTINUE_SEARCH;
}
#endif

int main(int argc, char **argv)
{
#ifdef Q_OS_WIN
    SetUnhandledExceptionFilter(crashFilter);
    logStage("start");
#endif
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
#ifdef Q_OS_WIN
    logStage("qt initialized");
#endif

    // Single instance: a second launch just asks the running one to show its window.
    QString dir = QStandardPaths::writableLocation(QStandardPaths::RuntimeLocation);
    if (dir.isEmpty()) dir = QDir::tempPath();
#ifdef Q_OS_WIN
    const QString socketName = QStringLiteral("dertihair");   // именованный канал, без пути
#else
    const QString socketName =
        dir + "/dertihair-" + qEnvironmentVariable("WAYLAND_DISPLAY", qEnvironmentVariable("DISPLAY")).replace('/', '_');
#endif
    // Лок-файл только по абсолютному пути: при запуске из «Пуск» рабочий каталог чужой,
    // относительный путь не даст tryLock сработать, и приложение молча выйдет.
    QString lockPath = socketName;
    if (!lockPath.contains(QLatin1Char('/'))) lockPath = dir + "/" + lockPath;
    QLockFile lock(lockPath + ".lock");
    lock.setStaleLockTime(0);
    const bool locked = lock.tryLock();
#ifdef Q_OS_WIN
    logStage(locked ? "lock ok" : "lock busy");
#endif
    const bool quitRequest = app.arguments().contains("--quit");
    if (!locked) {
        QLocalSocket s;
        s.connectToServer(socketName);
        if (!s.waitForConnected(1000)) {
#ifdef Q_OS_WIN
            logStage("second instance, server unreachable");
#endif
            return 1;
        }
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
#ifdef Q_OS_WIN
    logStage("main window created");
#endif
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
#ifdef Q_OS_WIN
    logStage("entering event loop");
#endif
    return app.exec();
}
