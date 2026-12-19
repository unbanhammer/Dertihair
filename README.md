# Dertihair

Порт [Dertihair](https://github.com/unbanhammer/Dertihair) на C++ и Qt 6: Windows и Linux из одного кода.

## Windows

Скачайте `Dertihair-1.0.0-3-windows-x64-setup.exe` из релизов и запустите. Ставится в `%LocalAppData%\Dertihair`, без прав администратора. Ярлык появится в «Пуске».

Запуск: `dertihair` (или из «Пуска»). `dertihair --tray` — сразу в трее, `dertihair --quit` — выход.

Настройки: `%AppData%\Dertihair\settings.ini`. Автозагрузка — переключатель в «Настройки → Автозагрузка» (пишет в ключ Run реестра).

## Linux

    sudo pacman -S --needed base-devel
    makepkg -si          # в папке проекта, зависимости подтянутся сами

Или готовый пакет из релизов: `sudo pacman -U dertihair-1.0.0-3-x86_64.pkg.tar.zst`.

Настройки: `~/.config/Dertihair/settings.ini`, формат как в Windows-версии: можно скопировать файл из `%AppData%\Dertihair\settings.ini`.

## Где работает

| Система | Оверлей |
|---|---|
| Windows 10/11 | поверх окон и полноэкранных без рамки; в эксклюзивном полноэкранном режиме прицел может не показываться |
| KDE Plasma (Wayland), Hyprland, Sway и другие с wlr-layer-shell | нативный слой поверх полноэкранных окон |
| X11 | поверх окон, в режиме «Авто» переезжает на монитор с полноэкранной игрой |
| GNOME (Wayland) | через XWayland: над нативными Wayland-играми может не отображаться |

## Мониторы

«Авто» ставит прицел на монитор с игрой, а если её нет — с курсором (на Wayland — активный монитор композитора). Если игра на другом экране, выберите его в «Настройки → Монитор», тогда прицел будет закреплён за этим монитором.

## Hyprland и Sway

Эти композиторы сами не запускают XDG-автозагрузку, добавьте строку в конфиг:

    exec-once = dertihair --tray     # hyprland.conf
    exec dertihair --tray            # sway/config

Значок в трее появится, если в панели есть модуль трея (в waybar — `tray`).

## Сборка из исходников

Зависимости: Qt 6 (Widgets, Network), CMake. На Linux нужны libxcb и, для Wayland-оверлея, layer-shell-qt (опционально).

    cmake -B build -DCMAKE_BUILD_TYPE=Release && cmake --build build -j$(nproc)

Кросс-сборка под Windows из-под Linux: `mingw-w64-gcc`, Qt для Windows и
`packaging/windows/mingw-toolchain.cmake`:

    cmake -B build-win -DCMAKE_TOOLCHAIN_FILE=packaging/windows/mingw-toolchain.cmake \
          -DCMAKE_BUILD_TYPE=Release -DCMAKE_PREFIX_PATH=/путь/до/Qt/6.8.3/mingw_64

Установщик: `packaging/windows/installer.nsi` (NSIS), в `staging/` кладётся `dertihair.exe` и Qt-библиотеки.