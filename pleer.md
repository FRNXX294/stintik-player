# pleer — Stintik Player (мини-плеер «сейчас играет» для Windows)

> **Файл-шпаргалка для возврата к проекту или передачи другому агенту. Читать первым.**
> Дата: 27.12.2026. Пользователь общается на русском — отвечать по-русски.
> Проект лежит в `C:\Users\thega\Desktop\плеер`.
> Для ИИ-агентов есть короткая памятка `AGENTS.md`, история изменений — в `CHANGELOG.md`.

## Текущее состояние (27.12.2026)

- Версия **v0.2.2** (тег `v0.2.2`), ветка `main`; remote `origin` —
  `https://github.com/FRNXX294/stintik-player` (публичный). Краткая история версий — `VERSIONS.md`,
  список задач — `TASKS.md`.
- Git-репозиторий полностью установлен и настроен: **Git for Windows 2.56.1.2** (`C:\Program Files\Git`).
  Метаданные репозитория лежат в папке `git` рядом с исходниками; в корне — файл `.git` с `gitdir: git`.
  Fine-grained PAT пользователя в файлы/конфиг не записывается (передаётся только в заголовке при push).
- Что работает: см. `CHANGELOG.md` → `[0.2.2]`, `[0.2.1]` и `[0.2.0]`. Коротко: обложки из API
  Яндекс Музыки, круглая вращающаяся обложка, реакция на сильные басы (WASAPI loopback, NAudio), три
  режима окна («поверх всех окон» — в полноэкранных играх виден, но сквозной для мыши, в т.ч. поверх
  игр, чьё окно само topmost, как CS2; с v0.2.2 также отключает «Оптимизацию полного экрана» Windows
  для exe игры, чтобы плеер был виден в F11-Minecraft; «поверх всех, кроме полноэкранных» — в
  полноэкранных играх скрыт под ними; в оконном режиме оба видны и кликабельны), плавное
  авто-сворачивание в трей при остановке музыки, защита от двойного запуска, тёмно-неоновый редизайн,
  векторное масштабирование. Собран самодостаточный single-file exe (~72,3 МБ) со встроенной иконкой
  `app.ico`; на рабочем столе — ярлык `Stintik Player.lnk`. Для передачи другу собран установщик
  `setup\dist\StintikPlayerSetup.exe` (~67,8 МБ, Inno Setup 7.1.1). Следующая версия (v0.3.0) —
  автообновление внутри приложения через GitHub Releases (репозиторий и токен уже есть, см. `TASKS.md`).

## Что это

Небольшой десктопный мини-плеер для Windows, который показывает, что сейчас играет,
в виде компактной плавающей карточки поверх окон:

- источник данных — **Windows SMTC / GSMTC** (`GlobalSystemMediaTransportControls`),
  поэтому работает не только с Яндекс Музыкой, но и с любым плеером, отдающим метаданные в Windows
  (Spotify, браузеры, Media Player, VLC/AIMP и т.д.);
- показывает круглую обложку (из SMTC или API Яндекс Музыки; иначе — неоновый шар с нотой),
  название, исполнителя/альбом, название источника, эквалайзер, прогресс и время;
- обложка **вращается как пластинка** при воспроизведении и **«подпрыгивает» на сильных басах**
  (лёгкое увеличение + вспышка неонового кольца);
- кнопки **назад / плей-пауза / вперёд**, перемотка кликом по полосе прогресса;
- окно без рамки: **перетаскивается** за карточку, **масштабируется** потягиванием за уголок
  (330–880 px по ширине, пропорции 2.75:1; всё пересчитывается векторно, без `Viewbox`);
- **три режима окна** (кнопка-булавка и меню трея):
  0 — не поверх окон, 1 — **поверх всех окон**, 2 — **поверх всех, кроме полноэкранных** (по умолчанию);
- в полноэкранной игре/видео на том же мониторе: в режиме 1 плеер **виден поверх игры, но сквозной
  для мыши** (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE` — клики и движение уходят в игру, окно не
  активируется); если окно игры само topmost (CS2 и др.), плеер раз в 350 мс переподнимается наверх
  topmost-слоя, поэтому не прячется под игрой; с v0.2.2 для полноэкранной игры плеер также отключает
  «Оптимизацию полного экрана» Windows (FSO) для exe игры (флаг
  `DISABLEDXMAXIMIZEDWINDOWEDMODE`, per-user, обратимо, без хуков; действует после перезапуска игры) —
  иначе Windows 11 не выводит обычные topmost-окна поверх F11-Minecraft; в режиме 2 плеер **скрыт под
  полноэкранным окном** (снимается `Topmost`, окно опускается в z-order под HWND полноэкранного окна)
  и тоже не перехватывает мышь; в оконном режиме оба режима видимы и кликабельны;
- **авто-сворачивание в трей**: при остановке/паузе музыки окно плавно затухает и скрывается,
  при возобновлении — плавно появляется без перехвата фокуса (можно отключить галочкой в трее);
- **один экземпляр**: повторный запуск показывает/поднимает уже открытое окно и выходит;
- позиция, размер, режим окна и настройки сохраняются в `%APPDATA%\StintikPlayer\settings.json`.

## Запуск для пользователя

- Готовый exe: `dist\StintikPlayer.exe` — **самодостаточный single-file** (~72,3 МБ): .NET runtime
  и NAudio упакованы внутрь, установленный .NET не требуется. Иконка `app.ico` встроена в exe.
- Для передачи другу: один файл `setup\dist\StintikPlayerSetup.exe` (~67,8 МБ) — русский мастер
  Inno Setup 7.1.1. Ставит плеер в `%LOCALAPPDATA%\Programs\Stintik Player` без прав администратора,
  создаёт ярлыки в «Пуск» и на рабочем столе, деинсталлятор в «Приложениях»; настройки в
  `%APPDATA%\StintikPlayer` при удалении не трогает. Нужна Windows 10 2004+ x64. Установщик без
  цифровой подписи — SmartScreen может предупредить («Подробнее» → «Выполнить в любом случае»).
- Ярлык на рабочем столе (у разработчика): `Stintik Player.lnk` → `dist\StintikPlayer.exe` (иконка из exe).
- Либо `run.bat` в корне папки (запускает `dist\StintikPlayer.exe`, а если его нет — `dotnet run -c Release`).
- У приложения нет окна в панели задач (`ShowInTaskbar=False`) — только карточка и иконка в трее.

## Стек и окружение

- **C# / WPF**, `TargetFramework net10.0-windows10.0.19041.0`, `UseWPF` + `UseWindowsForms` (для `NotifyIcon`),
  `Nullable=enable`, `ImplicitUsings=disable`, версия `0.2.2`.
- **NuGet:** `NAudio 2.2.1` — WASAPI loopback для бас-реакции.
- WinRT-проекции Windows SDK подтягиваются NuGet-пакетом при restore (сеть нужна только для восстановления).
- На машине нет Python и Node — не использовать их. .NET SDK: 10.0.301.
- **Git:** полноценный **Git for Windows 2.56.1.2** в `C:\Program Files\Git`
  (`C:\Program Files\Git\cmd\git.exe`). Если в текущей сессии PowerShell `git` не в PATH — вызывать по полному пути.

## Структура файлов

| Файл | Назначение |
|------|-----------|
| `StintikPlayer.csproj` | проект .NET 10 WPF, `NAudio 2.2.1`, версия 0.2.2, `<ApplicationIcon>app.ico</ApplicationIcon>` |
| `app.ico` | иконка приложения (7 размеров 16–256 px), встраивается в exe и используется ярлыком |
| `App.xaml`, `App.xaml.cs` | запуск, `ShutdownMode=OnExplicitShutdown`, single-instance, лог ошибок |
| `MainWindow.xaml` | вёрстка карточки (тёмный неон), круглая обложка, хало баса, кнопки, стили, тултипы |
| `MainWindow.xaml.cs` | логика: drag/resize, векторный `ApplyScale`, обновление UI, прогресс, вращение, бас-пульс, авто-трей, режимы окон, трей, настройки |
| `MediaSessionService.cs` | обёртка над GSMTC: выбор сессии, события, метаданные/таймлайн, обложки SMTC + запуск поиска высокого разрешения |
| `CoverArtService.cs` | поиск и загрузка обложек из API Яндекс Музыки (без токена), сопоставление, кэш 15 мин |
| `BassReactor.cs` | захват системного звука (WASAPI loopback, NAudio): выбор устройства, DSP, импульсы для UI |
| `FullscreenDetector.cs` | определяет полноэкранное приложение на переднем плане на том же мониторе |
| `FullscreenOptimization.cs` | без хуков отключает «Оптимизацию полного экрана» Windows для exe полноэкранной игры (флаг `DISABLEDXMAXIMIZEDWINDOWEDMODE` в `HKCU\...\AppCompatFlags\Layers`), исключает системные/UWP/не-игровые приложения |
| `TrayIcon.cs` | `NotifyIcon`, меню трея, иконка рисуется в коде (градиент + 3 белые полоски) |
| `AppSettings.cs` | JSON-настройки в `%APPDATA%\StintikPlayer\settings.json` |
| `run.bat` | запуск exe или `dotnet run` |
| `.gitignore` | исключены `bin/`, `obj/`, `dist/`, логи и т.п. |
| `dist\StintikPlayer.exe` | опубликованная самодостаточная single-file сборка ~72,3 МБ (в git не входит) |
| `setup\StintikPlayer.iss` | сценарий установщика Inno Setup 7.1.1 (русский мастер, per-user установка) |
| `setup\build.ps1` | сборка установщика (ищет `ISCC.exe`; при отсутствии exe делает publish) |
| `setup\README.md` | краткая инструкция по установщику |
| `setup\dist\StintikPlayerSetup.exe` | готовый установщик ~67,8 МБ (в git не входит, покрыт `dist/`) |
| `pleer.md` | этот файл |
| `AGENTS.md` | краткая памятка для ИИ-агентов (с чего начать, команды, правила) |
| `CHANGELOG.md` | история изменений (Keep a Changelog) |
| `TASKS.md` | список задач: сделано / запланировано / ждёт действий пользователя |
| `VERSIONS.md` | краткая история версий: что вошло в каждую версию |
| `git\` | метаданные git-репозитория (объекты, ссылки, конфиг) |
| `.git` | файл-указатель `gitdir: git` (не путать с одноимённой папкой `git`) |

## Как работает

### App.xaml.cs — запуск и single-instance
- `Mutex(true, @"Local\StintikPlayer.SingleInstance", out createdNew)`. Если второй экземпляр не получил
  мьютекс, он открывает событие `Local\StintikPlayer.ShowWindow` (до 6 попыток по 90 мс), шлёт `Set()`,
  освобождает мьютекс и завершается с кодом 0.
- Первый экземпляр держит `EventWaitHandle` и фоновый поток-слушатель; по сигналу через
  `Dispatcher.BeginInvoke` вызывает `MainWindow.BringToFrontFromSecondInstance()`.
- `ShutdownMode=OnExplicitShutdown` (см. `App.xaml`); выход — только через `ExitApp()`.
- Необработанные исключения (`DispatcherUnhandledException`, `AppDomain.UnhandledException`) пишутся
  в `%APPDATA%\StintikPlayer\error.log`.

### MediaSessionService
- `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()` → менеджер.
- Подписки: `CurrentSessionChanged`, `SessionsChanged` (менеджер) и `MediaPropertiesChanged`,
  `PlaybackInfoChanged`, `TimelinePropertiesChanged` (сессия) → событие `Changed`.
- `SelectSession()`: берёт `GetCurrentSession()`; если она не Playing, ищет Playing-сессию среди
  `GetSessions()`; если playing нет — возвращает текущую; если нет текущей — первую из списка.
  При отсутствии сессии делает отложенную (600 мс) повторную попытку.
- `ReadSnapshotAsync()` → `MediaSnapshot`: Title/Artist/Album/Source/ArtKey/Art(byte[])/Playing/
  HasTimeline/CanSeek/Start/End/Position/CanPrev/CanNext/CanPlayPause.
  Обложка читается из `props.Thumbnail` (`IRandomAccessStreamReference` → `OpenReadAsync` → `DataReader`),
  кэшируется по ключу `title|artist|album|source`.
- **Высокое разрешение обложки:** если SMTC не дал обложку или она меньше 500 px по ширине
  (`NeedsHighResCover`), для нового трека запускается фоновая загрузка `CoverArtService`;
  при успехе `_artBytes` заменяется, `_artRevision++`, вызывается `Changed`. При смене трека/закрытии
  загрузка отменяется через `CancellationTokenSource`; устаревший ответ не применяется (сверка `key == _artKey`).
- `FormatSource(aumid)` маппит AUMID в человекочитаемое имя («Яндекс Музыка», «Chrome», …).
- Все WinRT-вызовы обёрнуты в try/catch (сессии могут умирать).

### CoverArtService
- Поиск: `GET https://api.music.yandex.net/search?text=<artist title>&type=all&page=0` (без токена,
  таймаут 6 с, `SocketsHttpHandler` с декомпрессией, User-Agent браузера).
- Запросы по очереди: `артист + название`, `первый артист + название`, просто `название`.
- Разбор `result.tracks.results` и `result.albums.results`: оценка совпадения (нормализация текста,
  `ё`→`е`, токены исполнителей, `feat./ft./&/,`; точное название 10, вхождение 6, исполнители до 7,
  альбом +2, для альбомов −0,25); порог 9.0. `coverUri` (`%%` → `1000x1000`, `//` → `https://`),
  запасные варианты — `albums[0].coverUri`, `ogImage`. Скачивание до 8 МБ.
- Кэш в памяти 15 минут по `title|artist` (в т.ч. отрицательный результат; отмена не кэшируется).

### BassReactor (NAudio 2.2.1)
- **Универсально:** никаких имён устройств в коде. Фоновый поток каждые 40 мс читает
  `AudioMeterInformation.MasterPeakValue` всех активных render-устройств (список обновляется каждые 2 с),
  копит пики в окне 0,55 с и выбирает самое громкое устройство с пиком ≥ 0,004. Если захват ещё не
  запущен и звука нет — цепляется к устройству по умолчанию/первому. Смена устройства — если новое
  громче текущего более чем на `best > current*1.4 + 0.02` два окна подряд (защита от кратковременных
  всплесков на соседних виртуальных выходах, например SteelSeries Sonar). Умерший захват
  пересоздаётся.
  На тестовой машине музыка реально шла на `Headset Earphone (HyperX Virtual Surround Sound)`,
  хотя устройство по умолчанию — `SteelSeries Sonar - Gaming`; watcher выбирает HyperX.
- **DSP** на каждый `DataAvailable` (поток IEEE float 32 бит):
  - моно-сумма, 4 каскадных однополюсных ФНЧ (115 Гц, 24 дБ/окт) → RMS «низа»;
  - огибающая: атака 0,018 с, спад 0,16 с;
  - «фон» (`_baseline`): медленно тянется к огибающей (1,8 с), быстро падает на тишине (0,35 с);
  - импульс, если одновременно: `env ≥ 0.0012` (порог «это бас, а не шум»),
    `env ≥ baseline * 1.30`, прирост `env - prevEnv ≥ max(0.0004, baseline * 0.08)`,
    с прошлого импульса прошло ≥ 0,11 с;
  - сила = `clamp((env / max(0.0012, baseline) - 1.10) / 1.20, 0.35, 1.0)` → в проценты;
  - `EmitPulse` — `Interlocked.CompareExchange` (максимум), `TakePulse()` — `Interlocked.Exchange(..., 0)`
    возвращает 0..1. Пороги адаптивные (относительно собственного фона), поэтому работают при разной громкости.
- Диагностические свойства: `CurrentDeviceName`, `IsAvailable`, `CurrentEnvelope`, `CurrentBaseline`,
  `CurrentRawRms`, `CurrentLowRms`, `BlockCount` (в UI не используются, удобны для проб).
- Если захват недоступен — `IsAvailable=false`, исключений в UI нет. `Dispose()` останавливает поток,
  освобождает захват и устройства.

### MainWindow — окно и дизайн
- `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `ResizeMode=NoResize`,
  `ShowInTaskbar=False`, `WindowStartupLocation=Manual`; размер по умолчанию 440×160 DIP (2.75:1).
- `Root` (`Grid`) с `TranslateTransform RootSlide` — сдвиг всего окна при плавном скрытии/появлении.
- Карточка `Card`: тёмно-фиолетовый градиент, неоновая градиентная рамка, внутренние свечения
  (`AmbientGlowA/B`), `DropShadowEffect`; палитра: фиолет `#8B5CF6/#A78BFA/#C084FC`,
  розовый `#EC4899/#F472B6/#E879F9`, циан `#22D3EE`, текст `#F7F4FF`, вторичный `#A9A2C4`.
- **Векторное масштабирование:** `Viewbox` не используется. `ApplyScale(Width / 440)` вызывается
  из конструктора и `Window_SizeChanged`; пересчитывает `Card` (Margin/CornerRadius/Padding/BorderThickness),
  свечения, высоты строк, размеры обложки/хало, шрифты, кнопки, иконки, радиусы, `ResizeGrip`, прогресс.
  Обложка декодируется с `DecodePixelWidth=600` (`BitmapImage` + `CacheOption=OnLoad`, `Freeze`).
  Диапазон ширины `[330, 880]`, `Height = Width / 2.75`.
- **Обложка:** `ArtBorder` 98×98 (`CornerRadius=49`, `RenderTransformOrigin=0.5,0.5`,
  `ScaleTransform ArtPulseScale`), `ArtImage` (клип `EllipseGeometry ArtClip`), `ArtSheen` (градиентное
  кольцо-ободок), `ArtRotate` (`RotateTransform`) на контейнере; заглушка — `ArtFallbackOrb` (градиентный
  шар) + `ArtFallbackGlyph` (нота). Обновление — `SetArt(key, bytes, revision)`: пропускает повтор того же
  ключа/ревизии, отменяет старый `BitmapImage` при смене.
- **Хало баса:** `Ellipse BassHalo` (за обложкой, размер `artSize + 12*scale`, stroke `#D8B4FE` +
  `DropShadowEffect #E879F9`), `Visibility=Collapsed` по умолчанию, `RenderTransform` —
  `ScaleTransform BassHaloScale`. В `UpdatePulse(pulse)`: `ArtPulseScale = 1 + 0.085*pulse`;
  при `pulse > 0.004` хало видимо, `Opacity = 0.95*pulse`, масштаб `1 + 0.22*pulse`; иначе скрыто.
  Пульс в `OnRendering`: `trigger = _isPlaying ? _bass.TakePulse() : 0; if (trigger > _pulse) _pulse = trigger;
  _pulse *= exp(-dt / 0.17); if (_pulse < 0.004) _pulse = 0`.
- **Вращение обложки:** `StartSpin()` — `DoubleAnimation` на `RotateTransform.AngleProperty`
  (от текущего угла `% 360` до `from + 360` за `360/24 = 15 с`, `RepeatBehavior.Forever`).
  `StopSpin()` — снимает анимацию и фиксирует текущий угол `% 360` (на паузе обложка замирает).
  `ApplySnapshot` вызывает `StartSpin()`/`StopSpin()` по `s.Playing`; при `s == null` — `StopSpin()`.
- **Покадровый рендер:** `CompositionTarget.Rendering += OnRendering` (в конструкторе, отписка в `ExitApp`).
  Если окно скрыто — сбрасывает `_lastFrameTicks`, `_pulse`, вызывает `UpdatePulse(0)`.
  `dt` считается по `Stopwatch` (ограничен 0.1 с). В кадре: `UpdateEq(_eqTime, _isPlaying)`,
  бас-пульс, `UpdateProgress()`. Эквалайзер — 4 полоски `Eq1..Eq4` в `Canvas`, высоты по синусоидам
  от `_eqTime` (при паузе плоские, `EqCanvas.Opacity` 0.45; без сессии 0.4).
- **Прогресс:** позиция = `(_basePos - _startT) + (Playing ? _clock.Elapsed : 0)`, зажимается в `[0, dur]`;
  `ProgressHit` (высота 16, `IsHitTestVisible` только при `CanSeek`) по клику вызывает
  `TryChangePlaybackPositionAsync(target)`; `UpdateProgress` обновляет ширину заливки и время `мм:сс / мм:сс`.
- **Заглушка без сессии:** «Ничего не играет» / «Запусти музыку — подхвачу автоматически»,
  кнопки неактивны, чип источника скрыт, `StopSpin()`.
- **Перетаскивание:** `Card_MouseLeftButtonDown` → `DragMove()`, после чего `SaveSettings()` и
  `ScheduleRefresh()`; кнопки/прогресс/уголок помечают событие `Handled`.
- **Ресайз:** `ResizeGrip` (низ-право, `Cursor=SizeNWSE`) — `Grip_MouseDown/Move/Up` меняют `Width`
  в `[330, 880]`, `Height = Width / 2.75`; на время ресайза `_isResizing=true`.
- **Размещение:** `PlaceWindow()` — по умолчанию правый нижний угол рабочей области с отступом 24 DIP;
  сохранённая позиция проверяется на пересечение с виртуальным экраном и зажимается в границы.
  `ApplyInitialPosition()` вызывается из `App.OnStartup` после `Show()`.

### MainWindow — обновления и обложки
- `_media.Changed += () => Dispatcher.BeginInvoke(ScheduleRefresh)`; `ScheduleRefresh()` —
  однопоточная очередь: если цикл уже идёт, ставит `_refreshPending=true`; `RunRefreshLoopAsync()` крутит
  `ReadSnapshotAsync()` → `ApplySnapshot(snap)` до исчерпания флагов. Это исключает гонки и устаревшие
  применения при быстрой смене треков. После запуска/выхода из трея — `ScheduleRefresh()`.
- `ApplySnapshot(MediaSnapshot? s)` обновляет тексты, обложку, кнопки, `_isPlaying`, таймлайн, эквалайзер,
  вращение и авто-трей (см. ниже). `SetPlayState(playing)` переключает `PlayIcon`/`PauseIcon`.
- Кнопки: `PlayButton` → `TryTogglePlaybackAsync`, `PrevButton` → `TrySkipPreviousAsync`,
  `NextButton` → `TrySkipNextAsync`; после каждого действия `ScheduleRefresh()`.
  Кнопка Play активна при `CanPlayPause`, и т.д.

### MainWindow — авто-сворачивание в трей
- Константы: `AutoHideDelaySeconds = 0.4`, `FadeOutMs = 460`, `FadeInMs = 1000`,
  `HideSlideOffset = 20` (px).
- `DispatcherTimer _autoHideTimer` (200 мс). Логика: если окно не видно / ресайз / нет первого снимка —
  ничего; если опция выключена, музыка играет или нет «взвода» (`_autoHideArmed`) — сброс `_idleSince`;
  если `_idleSince == 0` — ничего (значит, не было перехода «играло → остановилось»);
  иначе через 0.4 с → `HideToTray(auto: true)`.
- `_idleSince` ставится **только** в `ApplySnapshot` при переходе `wasPlaying && !s.Playing`
  (и при `s == null`, если до этого `_isPlaying`). Поэтому запуск при уже стоящей на паузе музыке
  не прячет окно; после ручного показа/запуска плеер ждёт реального перехода в паузу.
- При `Playing=true` в `ApplySnapshot`: `_autoHideArmed = true`, `_idleSince = 0`,
  `CancelPendingHideFade()`, и если `_autoHidden` — `ShowWithFade(activate: false)` (без фокуса).
- `AnimateWindow(toOpacity, toSlideY, ms, opacityEase, slideEase)`: два `DoubleAnimation` с `CubicEase`
  на `Window.OpacityProperty` и `RootSlide.YProperty`. Скрытие — `EaseIn` (460 мс); появление —
  `EaseInOut` (1000 мс), мягкий старт/финиш.
- `FadeOutAndHideAsync(auto)`: `++_visibilityVersion`, анимация к 0 и сдвиг вниз, `await Task.Delay(490)`;
  если версия изменилась или окно уже скрыто — выход; иначе `Hide()`, `_autoHidden = auto`, сброс
  анимаций (`BeginAnimation(..., null)`), `Opacity = 1`, `RootSlide.Y = 0`.
- `ShowWithFade(activate)`: `++_visibilityVersion`, сброс анимаций, `Opacity = 0`, `RootSlide.Y = 20`;
  `ShowActivated = activate` (для авто-показа false, чтобы не отбирать фокус), `Show()`,
  `ApplyEffectiveTopmost()`, анимация к `Opacity=1, Y=0` за 1000 мс `EaseInOut`; при `activate` —
  `Activate()` и `Focus()`.
- `CancelPendingHideFade()`: если окно видно и анимация не в конечном состоянии — `++_visibilityVersion`
  и плавный возврат к `1.0 / 0.0` за 300 мс `EaseOut`.
- `HideToTray(auto = false)`: ручное скрытие (кнопка «—», трей, Alt+F4) сбрасывает `_autoHidden`,
  `_autoHideArmed=false`, `_idleSince=0` (не всплывёт само), сохраняет настройки, запускает
  `FadeOutAndHideAsync`, при первом ручном скрытии показывает balloon-подсказку (`HideHintShown`).
- `OnTrayToggleVisibility()`: видимо → `HideToTray()`; скрыто → `_autoHidden=false`,
  `_autoHideArmed=_isPlaying`, `ShowWithFade(activate: true)`.
- `BringToFrontFromSecondInstance()`: сбрасывает авто-флаги; если скрыто — `ShowWithFade(true)`;
  если видно — `ApplyEffectiveTopmost()` (+ переустановка `Topmost` при необходимости), `Activate()`,
  `Focus()`.
- `SetAutoHideOnStop(enabled)`: обновляет настройку, галочку в трее, сбрасывает таймеры; при включении
  `_autoHideArmed = IsVisible`; при выключении — снимает взвод и отменяет начатое затухание.
- `ExitApp()`: `_allowClose = true`, сохранение настроек, остановка таймеров, отписка от
  `CompositionTarget.Rendering`, `Dispose()` баса/медиа/трея, `Close()`, `Application.Current.Shutdown()`.
  `Window_Closing` без `_allowClose` отменяет закрытие и вызывает `HideToTray()`.

### MainWindow — режимы окна и поведение в полноэкранных приложениях
- `_topmostMode`: 0 — обычный (не поверх), 1 — поверх всех окон, 2 — поверх всех, кроме
  полноэкранных (по умолчанию). `SetTopmostMode(mode)`: clamp 0..2, `ApplyEffectiveTopmost()`,
  обновление галочек в трее, вида булавки (`SetPinVisual`, подсказка описывает поведение в
  полноэкранных играх) и сохранение (`TopmostMode`, `Topmost = null`).
- `CycleTopmostMode()` (клик по `PinButton`): 1 → 2 → 0 → 1 (из режима 2 по умолчанию: 2 → 0 → 1 → 2).
- `ApplyEffectiveTopmost()`:
  - `fullscreen = mode != 0 && TryGetForegroundFullscreen(out fullscreenWindow)` — проверяется для
    обоих режимов 1 и 2;
  - `shouldTopmost = mode == 1 || (mode == 2 && !fullscreen)`;
  - `SetClickThrough(fullscreen)` — в полноэкранном приложении click-through включается и в режиме 1,
    и в режиме 2 (в режиме 0 — никогда);
  - `Topmost = shouldTopmost` при отличии;
  - если `fullscreen && mode == 2` — `SetWindowPos(handle, fullscreenWindow, 0, 0, 0, 0,
    SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE)`: окно ставится в z-order сразу под полноэкранное. Одного
    снятия `Topmost` недостаточно: `HWND_NOTOPMOST` поднимает окно в начало не-topmost слоя, и над
    не-topmost полноэкранным окном (F11, видеоплеер, borderless-игра) оно осталось бы видимым.
  - если `fullscreen && mode == 1` — `SetWindowPos(handle, HWND_TOPMOST (-1), 0, 0, 0, 0,
    SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE)` на каждом тике таймера (с v0.2.1): многие игры (CS2 и др.)
    сами являются topmost-окном и при активации встают выше плеера, поэтому одного флага `Topmost`
    недостаточно — окно заново поднимается наверх topmost-слоя без активации/фокуса, оставаясь
    сквозным для мыши (`WS_EX_TRANSPARENT|WS_EX_NOACTIVATE` уже выставлены).
    Здесь же в v0.2.2 вызывается `EnsureFullscreenOptimizationOff(fullscreenWindow)`: для нового
    fullscreen-окна определяется exe процесса (`FullscreenOptimization.TryGetWindowProcess`), и если
    это не системное/UWP-приложение и не не-игра (см. списки в `FullscreenOptimization.cs`), для exe
    один раз выставляется флаг `DISABLEDXMAXIMIZEDWINDOWEDMODE` в
    `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` (с `~`, остальные флаги
    сохраняются). Путь дописывается в `settings.json → FullscreenOptimizationExes`, показывается
    balloon «…перезапустите игру». Если флаг уже был (например, у CS2) — приложение его не меняет и в
    свой список не добавляет. `_lastFsoWindow`/`_fsoCheckedExes` не дают повторять проверку на каждом
    тике; сбрасываются при переключении опции в трее.
  - Итог: режим 1 в полноэкранном приложении — `Topmost=true` + `WS_EX_TRANSPARENT|NOACTIVATE`,
    окно выше topmost-окна игры (виден, но сквозной для мыши); режим 2 — `Topmost=false` +
    click-through + под полноэкранным окном (не виден, мышь не перехватывает); вне полноэкранного
    режима оба режима видны и кликабельны.
- `SetClickThrough(enabled)`: через `WindowInteropHelper(this).Handle` и `GetWindowLong(GWL_EXSTYLE)`:
  включает `WS_EX_TRANSPARENT (0x20) | WS_EX_NOACTIVATE (0x08000000)` или снимает их;
  при изменении — `SetWindowLong` + `SetWindowPos(..., SWP_NOMOVE|SWP_NOSIZE|SWP_NOZORDER|SWP_NOACTIVATE|SWP_FRAMECHANGED)`.
  Флаги не трогаются, если состояние уже применено (`_clickThroughApplied && _isClickThrough == enabled`).
- `_topmostTimer` (350 мс): если окно видимо (`if (!IsVisible) return;`) — `ApplyEffectiveTopmost()`
  (нужно и для режима 1, чтобы ловить вход/выход из полноэкранного режима). Также
  `ApplyEffectiveTopmost` вызывается при показе (`IsVisibleChanged`, `ShowWithFade`), смене режима и
  в `BringToFrontFromSecondInstance`.
- `FullscreenDetector.TryGetForegroundFullscreenForWindow(ourWindow, out foregroundWindow)` (и
  обёртка `IsForegroundFullscreenForWindow(ourWindow)`): берёт `GetForegroundWindow()`,
  проверяет: другое окно (не наш PID), видимо, не свёрнуто, класс не оболочка (`Progman`, `WorkerW`,
  `Shell_TrayWnd`, `Shell_SecondaryTrayWnd`, `ForegroundStaging`, `MultitaskingViewFrame`),
  прямоугольник окна покрывает монитор с допуском ±2 px, монитор окна совпадает с монитором плеера
  (`MonitorFromWindow` + `GetMonitorInfo`). При совпадении возвращает HWND полноэкранного окна
  (нужен для опускания плеера в z-order). Все вызовы в try/catch.

### Трей и настройки
- `TrayIcon`: левый клик — `ToggleVisibility`; меню: «Показать / скрыть», разделитель,
  «Поверх всех окон» / «Поверх всех, кроме полноэкранных» / «Не поверх окон» (галочка у текущего),
  «Поверх полноэкранных игр (отключить оптимизацию полного экрана)» (CheckOnClick, по умолчанию
  включено, с v0.2.2), разделитель, «Сворачивать в трей при остановке музыки» (CheckOnClick, по
  умолчанию включено), разделитель, «Выход». События: `ToggleVisibility`, `TopmostModeChanged`,
  `DisableFullscreenOptimizationsToggled`, `AutoHideToggled`, `ExitRequested`.
  Иконка трея рисуется в коде (скруглённый квадрат с градиентом + 3 полоски).
- `AppSettings` (`%APPDATA%\StintikPlayer\settings.json`): `Left`, `Top`, `Width` (по умолчанию 440,
  при загрузке вне [330, 880] → 440), `TopmostMode` (0/1/2; при отсутствии — миграция:
  `Topmost == false` → 0, иначе → 2), `Topmost` (устаревшее, только чтение, `[JsonIgnore(WhenWritingNull)]`),
  `HideHintShown`, `AutoHideOnStop` (по умолчанию `true`), `DisableFullscreenOptimizations` (по
  умолчанию `true`, с v0.2.2), `FullscreenOptimizationExes` (список exe, которым приложение само
  добавило флаг FSO, чтобы вернуть при выключении опции; `null`/пусто — нечего возвращать).
  `ResolveTopmostMode()` вызывает `Load()`.
- `SetDisableFullscreenOptimizations(enabled)`: сохраняет опцию, обновляет галочку, сбрасывает
  кэш проверки; при выключении проходит по `FullscreenOptimizationExes`, снимает только флаг
  `DISABLEDXMAXIMIZEDWINDOWEDMODE` (`RemoveFlag`, остальные флаги и `~` сохраняются; если флагов не
  осталось — значение удаляется), очищает список, сохраняет настройки и показывает balloon; при
  включении — сохраняет и сразу вызывает `ApplyEffectiveTopmost()`.

### Иконки
Векторные `Path` (`Data` в `MainWindow.xaml`) для Play/Pause/Prev/Next/Pin/Hide/Close — чёткие на любом масштабе.
Иконка трея — GDI+ в `TrayIcon.CreateIcon()` (32×32, `GetHicon` + клон + `DestroyIcon`).

## Проверено

- `dotnet build -c Release` — 0 предупреждений, 0 ошибок; `dotnet publish -c Release -r win-x64
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist` собирает
  самодостаточный `dist\StintikPlayer.exe` ~72,3 МБ; запускается без установленного .NET, версия
  0.2.2 (75 857 135 байт), `error.log` не появляется. Ярлык `Stintik Player.lnk` на рабочем столе
  проверен (target/workdir/icon указывают на `dist\StintikPlayer.exe`).
- v0.2.2, живая диагностика Minecraft (27.12.2026, PrismLauncher `TerraFirmaGreg-Modern`, Minecraft
  1.20.1 Forge, окно `GLFW30`, PID `javaw.exe` 12188): логгер `%TEMP%\opencode\fs_live_diag.ps1` →
  `fs_live_diag.log`. До F11 окно `-8,-8,1928,1040` (`coversMon=False`), плеер не сквозной; после F11
  (20:33:27) окно `0,0,1920,1080` (`coversMon=True`, style `0x960A0000`, ex `0x00040010`), плеер
  `ex=0x08080028` (`topmost=True, clickThrough=True, noActivate=True`), в z-order выше игры,
  `WindowFromPoint` в центре плеера → окно `GLFW30`; при этом на экране плеер не виден — Windows 11
  не композитит topmost-окна поверх FSO-игры. У `cs2.exe` в `AppCompatFlags\Layers` уже был
  `~ DISABLEDXMAXIMIZEDWINDOWEDMODE WIN8RTM`, у `javaw.exe` — не было; для
  `PrismLauncher\java\java-runtime-gamma\bin\javaw.exe` флаг выставлен (вручную при диагностике,
  далее приложение делает это само).
- v0.2.2, ложное срабатывание: при проверке установщика «Ножницы» (`SnippingTool.exe` из
  `Program Files\WindowsApps`) на мгновение стали foreground fullscreen, и старая сборка добавила им
  флаг FSO и запись в `FullscreenOptimizationExes`. Исправлено: `IsSystemPath` (Windows,
  `Program Files\WindowsApps`, `%LOCALAPPDATA%\Microsoft\WindowsApps`) + расширенный список имён;
  значение в реестре и запись в настройках убраны.
- v0.2.2, живая проверка «плеер виден в F11-Minecraft после полного перезапуска игры» — ещё
  ожидается от пользователя (флаг уже стоит; см. `TASKS.md`).
- Живые треки Яндекс Музыки (в т.ч. «Young Kid» — IVOXYGEN, «нравится» — ethan evans): обложка из API
  в круге, название/исполнитель, прогресс, эквалайзер; при воспроизведении обложка вращается,
  на паузе замирает.
- Бас-реакция: по отладочным замерам (`%TEMP%\bassprobe`, лог `pulse-debug.log`) на треке 1–3 импульса/с
  с силой 0,35–1,0; в UI на кадрах видны вспышка хало (`hw=111`, `hs` до 1,21, `op` до 0,9) и масштаб
  обложки; захват шёл с HyperX (выбран watcher'ом), а не с тихого устройства по умолчанию.
- Режимы окна через UI Automation: `TopmostMode` 2 → 0 → 1 → 2, настройка сохраняется, `Topmost`
  2/1 — true, 0 — false, click-through в обычной обстановке выключен.
- Полноэкранный тест (WinForms-форма на весь экран 1920×1080, foreground форсировался
  `AttachThreadInput` + Alt-tap):
  - режим 1: во время формы плеер `ex=0x08080028` (`topmost=True, transparent=True, noactivate=True`),
    на скриншоте виден поверх формы; `WindowFromPoint` в центре плеера вернул форму (клики уходят
    в неё); после закрытия — `ex=0x00080008`, `transparent=False`, точка снова у плеера;
  - режим 2: во время формы плеер `ex=0x08080020` (`topmost=False, transparent=True, noactivate=True`),
    в z-order сразу под формой (ранг 27 против 26), на скриншоте не виден; `WindowFromPoint`
    вернул форму; после закрытия — `ex=0x00080008` (`topmost=True`, флаги сняты), точка у плеера.
- Полноэкранный тест v0.2.1 с **topmost**-формой (имитация окна игры, само окно `Topmost=true`):
  - режим 1: во время формы плеер `ex=0x08080028` (`topmost=True, transparent=True, noactivate=True`),
    в z-order выше формы (ранг 5 против 6), на скриншоте виден поверх; `WindowFromPoint` в центре
    плеера вернул форму (клики проходят в игру); после закрытия — `ex=0x00080008`, точка у плеера;
  - режим 2: во время формы плеер `ex=0x08080020` (`topmost=False`), в z-order ниже формы
    (ранг 11 против 10), на скриншоте скрыт; после закрытия — `topmost=True`, точка у плеера.
  Скриншоты: `%TEMP%\opencode\fs_mode1_visible.png`, `fs_mode2_hidden.png`; тестовые окна —
  `fullscreen_test.ps1`, `fullscreen_test_topmost.ps1`, проверки — `fs_mode1_check2.ps1`,
  `fs_mode2_check2.ps1`, `fs_topmost_mode1_check.ps1`.
- Авто-сворачивание (медиа-клавишей `VK_MEDIA_PLAY_PAUSE` и кнопкой PlayButton через UIA):
  запуск при паузе — окно остаётся видимым; пауза — плавное затухание (яркость пикселя внутри карточки
  падает за ~150 мс) и скрытие; возобновление — окно появляется без перехвата фокуса; ручное скрытие —
  пауза/плей не показывают окно; второй экземпляр (запуск `dist\StintikPlayer.exe` повторно) —
  завершается с кодом 0 и показывает окно.
- Масштабирование: ширина 880 (окно 880×320) и 330 (330×120) — вёрстка пересчитывается, текст и иконки
  чёткие, обложка и хало масштабируются.
- Трей: скрытие/возврат через UIA/иконку; balloon при первом ручном скрытии.

- Установщик проверен полным циклом (v0.2.0, v0.2.1, v0.2.2; ниже — прогон v0.2.2 27.12.2026):
  тихая установка (`/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS=desktopicon /DIR=<temp>`) — exit 0,
  установлены `StintikPlayer.exe` 72,34 МБ (0.2.2.0) и `unins000.exe`; ярлыки на рабочем столе и в
  «Пуск» указывают на установленную копию; запись HKCU
  `Uninstall\{8F3B2C6E-5A1D-4E9B-9C7A-3D2F1B6E4A90}_is1` (`DisplayName=Stintik Player`,
  `DisplayVersion=0.2.2`, `Publisher=Stintik`, `UninstallString`, `DisplayIcon`); установленная копия
  запускается (окно видно, `error.log` нет); тихое удаление — exit 0, папка, оба ярлыка и запись
  реестра удалены за ~1,6 с; рабочий ярлык и dist-плеер восстановлены. Authenticode установщика —
  `NotSigned` (SmartScreen предупредит). Размер установщика 0.2.2 — 71 080 541 байт, SHA-256
  `E4BE8848EE679E444995E1C46BF18741BD0EEB46D300EE7AB9D988F27AD5E1D7` (совпадает с копией в
  `Desktop\setup player`).

## Установщик (`setup`)

- `setup\StintikPlayer.iss` — Inno Setup 7.1.1 (сценарий совместим с 6.3+); `.iss` сохранён с
  UTF-8 BOM (кириллица в описаниях). `AppId={{8F3B2C6E-5A1D-4E9B-9C7A-3D2F1B6E4A90}`,
  `AppName=Stintik Player`, `AppVersion=0.2.2`, `AppPublisher=Stintik`, `PrivilegesRequired=lowest`,
  `DefaultDirName={localappdata}\Programs\Stintik Player`, `DisableDirPage=yes`,
  `DisableProgramGroupPage=yes`, `ArchitecturesAllowed=x64compatible`,
  `ArchitecturesInstallIn64BitMode=x64compatible`, `MinVersion=10.0.19041`, `Compression=lzma2/fast`,
  `SolidCompression=yes`, `WizardStyle=modern`, `SetupIconFile=..\app.ico`,
  `UninstallDisplayName={#AppName}`, `UninstallDisplayIcon={app}\StintikPlayer.exe`, русский язык
  (`compiler:Languages\Russian.isl`).
- Секции: `[Files]` — `..\dist\StintikPlayer.exe` → `{app}`; `[Icons]` — ярлык
  `{autoprograms}\Stintik Player` и `{autodesktop}\Stintik Player` (задача `desktopicon`, отмечена
  по умолчанию; `IconFilename={app}\StintikPlayer.exe`); `[Run]` — запуск после установки
  (`nowait postinstall skipifsilent`); деинсталлятор `unins000.exe` создаётся Inno автоматически.
  Настройки `%APPDATA%\StintikPlayer` не удаляются.
- Сборка: `powershell -NoProfile -ExecutionPolicy Bypass -File setup\build.ps1` (или
  `ISCC.exe setup\StintikPlayer.iss`). `build.ps1` ищет `ISCC.exe` в `ISCC_PATH`, PATH,
  `%LOCALAPPDATA%\Programs\Inno Setup 7/6`, `Program Files (x86)\Inno Setup 7/6` и во временной
  папке `%TEMP%\opencode\inno\app`; если нет `..\dist\StintikPlayer.exe` — сам запускает
  self-contained publish. Результат — `setup\dist\StintikPlayerSetup.exe` (~67,8 МБ, ~12 с).
- Локально Inno Setup 7.1.1 установлен только во временную папку `%TEMP%\opencode\inno\app`
  (не в систему); на другой машине для пересборки нужен установленный Inno Setup 7.1.1 / 6.3+.
- Тихая установка/удаление: `StintikPlayerSetup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
  /DIR="<папка>" /TASKS=desktopicon` и `unins000.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART`;
  запись реестра — `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F3B2C6E-5A1D-4E9B-9C7A-3D2F1B6E4A90}_is1`.
- Установщик не подписан (`Authenticode: NotSigned`) — при запуске у друга возможен SmartScreen:
  «Подробнее» → «Выполнить в любом случае».

## Известные ограничения и идеи для развития

- **Обложки** ищутся только в каталоге Яндекс Музыки; для треков, которых там нет (или при несовпадении
  оценки ≥ 9.0), остаётся обложка SMTC или заглушка. Deezer/iTunes как резерв не подключены.
- **Бас-реакция** работает по системному миксу (WASAPI loopback) и привязана к общему воспроизведению:
  звук из игры/видео тоже может вызывать «подпрыгивание», пока плеер считает, что музыка играет.
  На тихих треках без выраженного низа импульсов почти нет — пороги адаптивные, но физику не обмануть.
- **Авто-сворачивание** реагирует только на переход «играет → пауза/стоп», который виден в SMTC;
  если плеер-источник не обновляет SMTC при паузе, окно не скроется. Задержка 0,4 с и длительности
  анимаций (460/1000 мс) — константы в начале `MainWindow.xaml.cs`.
- **Режимы 1/2 в полноэкранных приложениях**: проверка переднего плана идёт раз в 350 мс; очень
  короткие переключения могут не успеть обработаться. Полноэкранным считается окно, покрывающее весь
  монитор (±2 px) того же монитора, что и плеер; «оконный» прямоугольник меньше монитора не считается
  (для него плеер в режимах 1/2 остаётся topmost и кликабелен). В режиме 1 в полноэкранной игре
  плеер виден (в т.ч. поверх игр, чьё окно само topmost, — с v0.2.1), но не кликабелен (управление —
  из трея или после выхода из полноэкранного режима). С v0.2.2 дополнительно отключается
  «Оптимизация полного экрана» Windows (FSO) для exe полноэкранной игры: Windows 11 переводит
  F11-Minecraft (`GLFW30`, borderless) в независимый flip-режим и не композитит поверх него обычные
  topmost-окна; флаг `DISABLEDXMAXIMIZEDWINDOWEDMODE` в `AppCompatFlags\Layers` (per-user, HKCU)
  оставляет игру в обычном безрамочном окне, где плеер виден и сквозен. Настройка действует только
  после **полного перезапуска игры**, файлы игры не меняются, отключается галочкой в трее (снимается
  только наш флаг). Системные/UWP-приложения, браузеры, лаунчеры, «Ножницы», Game Bar не трогаются.
  Если игра запущена от администратора, а плеер — нет, путь к exe может быть недоступен. Настоящий
  **эксклюзивный полноэкранный режим** (exclusive fullscreen, не FSO) без хуков/инъекций в игру
  по-прежнему не гарантируется (сознательно не делаем) — помогает оконный/безрамочный режим игры.
  Проверка v0.2.1 была на имитации topmost-полноэкранного окна; v0.2.2 в F11-Minecraft ждёт живой
  проверки после перезапуска игры (флаг уже выставлен).
- **Автообновления в приложении пока нет** — запланировано на v0.3.0 (GitHub Releases, кнопка
  «Обновить», проверка `latest.json`, SHA-256, тихая установка/перезапуск; см. `TASKS.md`).
  Установщик без цифровой подписи (SmartScreen может предупредить).
- Нет горячих клавиш, настройки прозрачности/цвета акцента, автозапуска с Windows, выбора источника вручную.
- Иконка трея рисуется в рантайме; `app.ico` — иконка exe и ярлыка на рабочем столе.
- Списки задач и версий пока локальные (`TASKS.md`, `VERSIONS.md`); для Notion нужна интеграция
  (токен и ID страницы).

## Git

- **Git for Windows 2.56.1.2** установлен в `C:\Program Files\Git` (в новом терминале `git` доступен из PATH;
  в текущей сессии может понадобиться полный путь `& 'C:\Program Files\Git\cmd\git.exe'`).
- Репозиторий: `C:\Users\thega\Desktop\плеер`, ветка `main`. **Метаданные репозитория лежат
  в папке `git\` внутри проекта**, а не в скрытой `.git`. В корне — файл `.git` с содержимым `gitdir: git`.
  При копировании/переносе проекта переносить папку `git` и файл `.git` вместе с исходниками.
- Локальная подпись коммитов: `user.name=opencode`, `user.email=opencode@local`.
- Теги: `v0.1.0`, `v0.2.0`, `v0.2.1`, `v0.2.2`. История: `git log --oneline --decorate`, `CHANGELOG.md`,
  `VERSIONS.md`.
- Remote `origin` — `https://github.com/FRNXX294/stintik-player.git` (публичный репозиторий
  пользователя, создан 27.12.2026). Аутентификация — fine-grained PAT из чата, **только через
  временный заголовок** `git -c http.extraHeader="Authorization: Basic <base64(x-access-token:TOKEN)>"`
  (или `Bearer` для REST API); в URL remote, `.git/config` и файлы проекта токен не записывать.
  Токен был отправлен в чат — в конце работ предложить пользователю отозвать/перевыпустить его.
- Сборки (`bin/`, `obj/`, `dist/`) и логи в git не попадают.

## Подводные камни для следующего агента

- Терминал в этой среде — Windows PowerShell 5.1: в `Add-Type` нельзя C#-интерполяцию строк (`$"..."`),
  только конкатенация/`string.Format`; `GetWindowThreadProcessId` объявлять возвращающим `uint`
  (не `IntPtr`), иначе ошибка компиляции; вывод кириллицы настраивать
  `[Console]::OutputEncoding = [System.Text.Encoding]::UTF8`.
- Скрипты `.ps1`, запускаемые через `powershell.exe -File`, без BOM читаются как ANSI: кириллицу
  в путях/строках таких скриптов лучше не использовать (передавать путь через переменную окружения
  или писать файл с BOM / только ASCII).
- Пользователь часто играет в Minecraft/CS — не дёргать реальную мышь, не спамить кликами;
  UI-проверки делать через UI Automation / скриншоты. Тестовые полноэкранные окна закрывать в `finally`.
- `Get-Process StintikPlayer | MainWindowHandle` может вернуть 0 — hwnd искать через `EnumWindows`
  по PID + `IsWindowVisible` + размеру, либо через UIA.
- WPF-окно с `ShowInTaskbar=False` + `Topmost=True` может случайно перетащиться, если в момент появления
  под курсором зажата ЛКМ. Позиция сохраняется при перетаскивании/ресайзе/скрытии/выходе.
- `CharacterSpacing` в WPF `TextBlock` не существует (это UWP) — не добавлять.
- `props.Thumbnail` имеет тип `IRandomAccessStreamReference` (не `RandomAccessStreamReference`).
- `ReferenceEquals` для WinRT-сессий может не срабатывать при повторном получении обёртки —
  следить, чтобы подписки на события не размножались (подписка идёт в `SwitchSession`).
- `Window.Closing` без `_allowClose` отменяет закрытие и прячет в трей; `ExitApp()` ставит `_allowClose`.
- `Window.Opacity` анимируется на окне с `AllowsTransparency=True` — не заменять на прозрачность фона.
- `BassReactor`: пороги в RMS после ФНЧ маленькие (0.001–0.005 на тихих треках), не увеличивать
  `TriggerFloorRms` обратно до 0.03 — на тихой музыке импульсов не будет.
- NAudio тянет `NAudio.Core`, `NAudio.Wasapi`, `NAudio.WinMM`; при публикации self-contained
  single-file (`IncludeNativeLibrariesForSelfExtract=true`, сжатие) всё, включая .NET runtime,
  упаковывается в `dist\StintikPlayer.exe` (~72,3 МБ); при первом запуске native-библиотеки
  распаковываются во временную папку, поэтому старт окна ~1–2 с.
- **Снятие `Topmost` не прячет окно под не-topmost полноэкранным приложением**: `HWND_NOTOPMOST`
  поднимает окно в начало не-topmost слоя. Для режима 2 нужно опускать окно в z-order через
  `SetWindowPos(нашHwnd, hwndПолноэкранногоОкна, 0,0,0,0, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE)`.
- **Игра сама может быть topmost-окном** (CS2 и др.): при активации она встаёт в начало topmost-слоя
  выше плеера, и одного `Topmost=true` недостаточно — в режиме 1 плеер оказывается под игрой (баг
  исправлен в v0.2.1). Решение: пока активен полноэкранный режим, на каждом тике `_topmostTimer`
  (350 мс) заново вызывать `SetWindowPos(handle, HWND_TOPMOST, 0,0,0,0,
  SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE)` — без активации/фокуса и не снимая click-through. Тест —
  полноэкранное окно с `Topmost=true` (`%TEMP%\opencode\fullscreen_test_topmost.ps1`,
  `fs_topmost_mode1_check.ps1`, скриншот `fs_mode1_visible.png`).
- **FSO / «Оптимизация полного экрана» (Windows 11) — причина невидимости в Minecraft F11 (v0.2.2):**
  даже при `Topmost=true`, click-through и z-order выше игры Windows не выводит обычное topmost-окно
  поверх игры, которую FSO перевёл в independent flip (borderless fullscreen GLFW = `GLFW30`,
  rect `0,0,1920,1080`, style `0x960A0000`, ex `0x00040010`). Проверка — `fs_live_diag.ps1` /
  `fs_live_diag.log` (каждые 150 мс пишет foreground/rect/style/ex, окно игрока и `WindowFromPoint`).
  Решение без хуков — флаг совместимости Windows `DISABLEDXMAXIMIZEDWINDOWEDMODE` в
  `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` для exe игры (значение
  `~ DISABLEDXMAXIMIZEDWINDOWEDMODE`, остальные токены сохраняются). У CS2 такой флаг уже был
  (`~ DISABLEDXMAXIMIZEDWINDOWEDMODE WIN8RTM`), у `javaw.exe` PrismLauncher — нет. Флаг действует
  только после полного перезапуска игры. Приложение (`FullscreenOptimization.cs`) ставит его само
  при обнаружении fullscreen-игры в режиме 1; список своих exe — в `FullscreenOptimizationExes`.
  **Не ставить флаг системным/UWP-приложениям:** «Ножницы» (`Program Files\WindowsApps\...\
  SnippingTool.exe`) и другие UWP-оверлеи тоже бывают fullscreen foreground; `IsSystemPath` +
  `SkippedExeNames` их отсекают. Если правишь списки — проверь, что `SnippingTool.exe` не попадает
  в реестр и в `FullscreenOptimizationExes`. В настоящем эксклюзивном fullscreen (не FSO) это не
  гарантируется (нужны хуки в игру, чего мы не делаем).
- Запущенный `StintikPlayer.exe` блокирует пересборку/публикацию в `dist` — перед публикацией закрыть
  процесс, после проверки запустить `dist\StintikPlayer.exe` (или оставить как нужно пользователю).
- Ярлык на рабочем столе (у разработчика): `Stintik Player.lnk` → `C:\Users\thega\Desktop\плеер\dist\StintikPlayer.exe`
  (рабочая папка — `dist`, иконка — из exe). Название приложения не менять — «Stintik Player».
  При тестах установщика этот ярлык перезаписывается — сохранять копию `.lnk` и восстанавливать.
- Inno Setup `.iss` с кириллицей сохранять с UTF-8 BOM; установщик собирается только при наличии
  `..\dist\StintikPlayer.exe` (72,3 МБ self-contained). `setup\dist\` игнорируется git правилом `dist/`.
- При тестовой установке `StintikPlayerSetup.exe` не забывать удалять тестовую копию (`unins000.exe
  /VERYSILENT`) и восстанавливать рабочий ярлык + запущенный dist-плеер.

## Чек-лист следующей сессии

1. Прочитать `pleer.md`, `TASKS.md`, `VERSIONS.md`, проверить `git log --oneline --decorate` и `git status`.
2. Сборка: `dotnet build -c Release`; публикация: команда из раздела «Проверено».
3. Запустить `dist\StintikPlayer.exe`, проверить на живом треке: обложка, вращение, бас-пульс,
   плавное появление/скрытие при паузе, режимы окна.
4. **v0.3.0: автообновление в приложении через GitHub Releases** — репозиторий
   `https://github.com/FRNXX294/stintik-player` и fine-grained PAT уже есть (токен только из чата, в
   файлы не писать); схема — в `TASKS.md`. Первый релиз v0.3.0 выложить вручную/скриптом, дальше
   обновления идут через кнопку в приложении. Проверить обновление на тестовом релизе (v0.3.0 →
   v0.3.1 или локальный `latest.json`) до того, как раздавать другу.
5. Спросить пользователя, виден ли плеер в F11-Minecraft после полного перезапуска игры (v0.2.2,
   режим 1) и в CS2. Если в Minecraft всё ещё не виден — снять новый лог `fs_live_diag.ps1`
   (проверить, какой exe у процесса игры, есть ли флаг в реестре, не запущена ли игра от админа).
6. Идеи: резервные источники обложек (Deezer), настройки таймингов/порогов из UI, горячие клавиши,
   автозапуск, выбор сессии вручную, синхронизация задач с Notion (нужна интеграция).
