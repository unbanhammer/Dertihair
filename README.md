# Dertihair для Arch Linux

Порт [Dertihair](https://github.com/unbanhammer/Dertihair) на C++ и Qt 6.

## Установка

    sudo pacman -S --needed base-devel
    makepkg -si          # в папке проекта, зависимости подтянутся сами

Запуск: `dertihair` (или из меню приложений). `dertihair --tray` — сразу в трее, `dertihair --quit` — выход.

## Где работает

| Окружение | Оверлей |
|---|---|
| KDE Plasma (Wayland), Hyprland, Sway и другие с wlr-layer-shell | нативный слой поверх полноэкранных окон |
| X11 | поверх окон, в режиме «Авто» переезжает на монитор с полноэкранной игрой |
| GNOME (Wayland) | через XWayland: над нативными Wayland-играми может не отображаться |

На Wayland режим «Авто» ставит прицел на активный монитор. Если игра на другом экране, выберите его в «Настройки → Монитор».

## Hyprland и Sway

Эти композиторы сами не запускают XDG-автозагрузку, добавьте строку в конфиг:

    exec-once = dertihair --tray     # hyprland.conf
    exec dertihair --tray            # sway/config

Значок в трее появится, если в панели есть модуль трея (в waybar — `tray`).

## Настройки

`~/.config/Dertihair/settings.ini`, формат как в Windows-версии: можно скопировать файл из
`%AppData%\Dertihair\settings.ini`.

## Отличия от Windows-версии

- Реестр заменён на `~/.config/autostart/`.
- Добавлены выбор монитора и `--quit`.
- Анимации упрощены: нет «шлейфа» при прокрутке каталога. Фон «болтается» за окном только на X11.
