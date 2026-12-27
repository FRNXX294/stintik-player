# Stintik Player

Мини-плеер «сейчас играет» для Windows: компактная плавающая карточка с обложкой, названием трека, исполнителем, прогрессом и управлением поверх всех окон.

![Windows](https://img.shields.io/badge/Windows-10%202004%2B%20x64-0078D6?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-C%23-8B5CF6)

## Возможности

- **Сейчас играет** через Windows SMTC/GSMTC — Яндекс Музыка, браузеры, Spotify, Media Player, VLC и другие плееры.
- **Обложки** из SMTC или API Яндекс Музыки (если плеер не отдаёт картинку); круглая вращающаяся обложка-«пластинка», на паузе замирает.
- **Реакция на басы** (NAudio 2.2.1, WASAPI loopback, без микрофона): обложка «подпрыгивает», вокруг вспыхивает неоновое кольцо.
- **Три режима окна** (кнопка-булавка или меню трея):
  - `0` — не поверх окон;
  - `1` — **поверх всех окон**: в полноэкранной игре плеер виден, но мышь и клики проходят сквозь него;
  - `2` — **поверх всех, кроме полноэкранных** (по умолчанию): в полноэкранной игре плеер скрыт под ней.
- **Полноэкранные игры без хуков и инъекций**:
  - v0.2.1 — плеер переподнимается поверх игр, чьё окно само `Topmost` (например, CS2);
  - v0.2.2 — отключает «Оптимизацию полного экрана» Windows (FSO) для exe игры, чтобы плеер был виден в F11-Minecraft; настройка per-user, обратимая, меняется только флаг совместимости в реестре (действует после перезапуска игры).
- **Авто-сворачивание в трей** при остановке/паузе музыки и плавное появление при возобновлении (задержка 0,4 с; можно отключить в трее).
- Перетаскивание, масштабирование 330–880 px, один экземпляр приложения, настройки в `%APPDATA%\StintikPlayer\settings.json`.

## Установка

1. Скачайте `StintikPlayerSetup.exe` со страницы **[Releases](../../releases/latest)**.
2. Запустите установщик — права администратора не нужны, установка в `%LOCALAPPDATA%\Programs\Stintik Player`.
3. Установщик создаст ярлыки в «Пуск» и на рабочем столе. Настройки в `%APPDATA%\StintikPlayer` при удалении не удаляются.

Установщик не подписан цифровым сертификатом, поэтому SmartScreen может предупредить: **«Подробнее» → «Выполнить в любом случае»**.

Требования: Windows 10 2004+ (сборка 19041) или Windows 11, x64. .NET устанавливать не нужно — он внутри exe.

## История версий

- [CHANGELOG.md](CHANGELOG.md) — подробные изменения по версиям (Keep a Changelog).
- [VERSIONS.md](VERSIONS.md) — краткая история версий.
- [Releases](../../releases) — скачать установщик и почитать заметки к каждой версии.

## Сборка из исходников

Нужен .NET SDK 10.

```powershell
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist
```

Установщик (Inno Setup 7.1.1 или 6.3+):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File setup\build.ps1
# результат: setup\dist\StintikPlayerSetup.exe
```

## Структура

| Путь | Назначение |
|------|------------|
| `MainWindow.xaml`, `MainWindow.xaml.cs` | карточка плеера, анимации, режимы окна, авто-трей, обновления UI |
| `MediaSessionService.cs` | чтение текущего трека через Windows SMTC/GSMTC |
| `CoverArtService.cs` | поиск обложек в API Яндекс Музыки |
| `BassReactor.cs` | захват системного звука (WASAPI loopback) и бас-детектор |
| `FullscreenDetector.cs` | определение полноэкранного приложения на переднем плане |
| `FullscreenOptimization.cs` | отключение «Оптимизации полного экрана» для exe игр (без хуков) |
| `AppSettings.cs` | настройки в `%APPDATA%\StintikPlayer\settings.json` |
| `TrayIcon.cs` | иконка и меню в системном трее |
| `setup/` | сценарий и сборка установщика Inno Setup |
| `CHANGELOG.md`, `VERSIONS.md` | изменения по версиям |

## Лицензия

Проект распространяется как есть, без явной лицензии.
