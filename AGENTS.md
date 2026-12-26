# AGENTS.md — памятка для ИИ-агентов

Проект: **Stintik Player** — мини-плеер «сейчас играет» для Windows (C# / WPF, .NET 10).
Папка проекта: `C:\Users\thega\Desktop\плеер` — это git-репозиторий, ветка `main`.

## С чего начать

1. Прочитай `pleer.md` — полное описание архитектуры, UI, проверок и подводных камней.
2. Посмотри `CHANGELOG.md` — что сделано (актуальная версия **v0.2.0**).
3. Выполни `git log --oneline -10 --decorate` и `git status` — последние изменения и состояние.

## Быстрые команды (из папки проекта)

| Действие | Команда |
|----------|---------|
| Сборка | `dotnet build -c Release` |
| Запуск собранного | `dist\StintikPlayer.exe` или `run.bat` |
| Запуск из исходников | `dotnet run -c Release` |
| Публикация | `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist` |
| Установщик | `powershell -NoProfile -ExecutionPolicy Bypass -File setup\build.ps1` → `setup\dist\StintikPlayerSetup.exe` (нужен Inno Setup 7.1.1 / 6.3+; локально `ISCC.exe` в `%TEMP%\opencode\inno\app`) |
| История | `git log --oneline --decorate` |
| Состояние | `git status` |

## Правила работы

- Гитустановка: полноценный Git for Windows (`C:\Program Files\Git`, в системном PATH), метаданные — в `git\`, указатель — файл `.git`. Если `git` не найден в текущей сессии — `& 'C:\Program Files\Git\cmd\git.exe'`.
- Отвечать пользователю **по-русски**; периодически сообщать, на каком этапе работа.
- После значимых изменений обновлять `CHANGELOG.md` и `pleer.md` и делать коммит.
- `.NET SDK 10` установлен; Python и Node отсутствуют — не использовать.
- UI-проверки делать через UI Automation / скриншоты, не дёргать реальную мышь: пользователь может играть.
  Не шуметь звуком в наушники пользователя; музыку надолго не останавливать.
- Настройки приложения: `%APPDATA%\StintikPlayer\settings.json`; ошибки: `%APPDATA%\StintikPlayer\error.log`.
- Запущенный `StintikPlayer.exe` блокирует пересборку в `dist` — перед публикацией закрыть процесс
  (`Stop-Process -Name StintikPlayer -Force`), после проверки вернуть к жизни (`dist\StintikPlayer.exe`).

## Что уже реализовано (v0.2.0)

- обложки через API Яндекс Музыки (`CoverArtService`), круглая вращающаяся обложка-«пластинка»;
- реакция на сильные басы (`BassReactor`, NAudio 2.2.1, WASAPI loopback, выбор активного выхода):
  «подпрыгивание» обложки + неоновое хало;
- три режима окна (0 — не поверх, 1 — поверх всех, 2 — поверх всех, кроме полноэкранных):
  в полноэкранном приложении на том же мониторе режим 1 остаётся видимым, но сквозным для мыши,
  режим 2 скрывается под полноэкранным окном (z-order ниже него) и не перехватывает мышь; в оконном
  режиме оба видны и кликабельны (`FullscreenDetector`);
- самодостаточный single-file exe `dist\StintikPlayer.exe` (~72,3 МБ, .NET и NAudio внутри, иконка
  `app.ico`) и ярлык «Stintik Player» на рабочем столе;
- установщик для отправки другу `setup\dist\StintikPlayerSetup.exe` (~67,8 МБ, Inno Setup 7.1.1,
  исходник `setup\StintikPlayer.iss`, сборка `setup\build.ps1`): ставит плеер в
  `%LOCALAPPDATA%\Programs\Stintik Player` без прав администратора, создаёт ярлыки в «Пуск» и на
  рабочем столе, деинсталлятор; настройки `%APPDATA%\StintikPlayer` не удаляет; не подписан
  (SmartScreen может предупредить);
- плавное авто-сворачивание в трей при остановке музыки и плавное появление при возобновлении
  (задержка 0.4 с, скрытие 460 мс, появление 1000 мс `EaseInOut`; настройка `AutoHideOnStop` в трее);
- защита от двойного запуска (Mutex + событие), тёмно-неоновый редизайн, векторное масштабирование.

## Возможные следующие шаги

- обратная связь пользователя по таймингам анимаций, бас-реакции и дизайну;
- резервные источники обложек (Deezer), горячие клавиши, автозапуск, выбор сессии вручную.
