# AGENTS.md — памятка для ИИ-агентов

Проект: **Stintik Player** — мини-плеер «сейчас играет» для Windows (C# / WPF, .NET 10).
Папка проекта: `C:\Users\thega\Desktop\плеер` — это git-репозиторий, ветка `main`.

## С чего начать

1. Прочитай `pleer.md` — полное описание архитектуры, UI, проверок и подводных камней.
2. Посмотри `CHANGELOG.md` — что уже сделано (v0.1.0) и что запланировано в `[Unreleased]`.
3. Выполни `git log --oneline -10 --decorate` и `git status` — последние изменения и состояние.

## Быстрые команды (из папки проекта)

| Действие | Команда |
|----------|---------|
| Сборка | `dotnet build -c Release` |
| Запуск собранного | `dist\StintikPlayer.exe` или `run.bat` |
| Запуск из исходников | `dotnet run -c Release` |
| Публикация | `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist` |
| История | `git log --oneline --decorate` |
| Состояние | `git status` |

## Правила работы

- Гитустановка: полноценный Git for Windows (`C:\Program Files\Git`, в системном PATH), метаданные — в `git\`, указатель — файл `.git`.
- Отвечать пользователю **по-русски**.
- После значимых изменений обновлять `CHANGELOG.md` и `pleer.md` и делать коммит.
- `.NET SDK 10` установлен; Python и Node отсутствуют — не использовать.
- UI-проверки делать через UI Automation / скриншоты, не дёргать реальную мышь: пользователь может играть.
- Настройки приложения: `%APPDATA%\StintikPlayer\settings.json`; ошибки: `%APPDATA%\StintikPlayer\error.log`.
- Запущенный `StintikPlayer.exe` блокирует пересборку в `dist` — перед публикацией закрыть процесс
  (`Stop-Process -Name StintikPlayer -Force`), после проверки вернуть к жизни.

## Текущий фокус (см. `CHANGELOG.md` → `[Unreleased]`)

- обложки через API Яндекс Музыки (поиск работает без токена);
- векторное масштабирование без потери качества;
- редизайн: темнее, тёмно-фиолетовый неон;
- защита от двойного запуска.
