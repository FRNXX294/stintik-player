using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace StintikPlayer;

public partial class MainWindow : Window
{
    private const double BaseWidth = 440;
    private const double BaseHeight = 160;
    private const double Aspect = BaseWidth / BaseHeight; // 2.75
    private const double MinWindowWidth = 330;
    private const double MaxWindowWidth = 880;
    private const int CoverDecodeWidth = 600;
    private const double ArtSpinDegreesPerSecond = 24.0; // ~15 секунд на оборот
    private const double PulseScaleAmount = 0.085;       // на сильном басе обложка +8.5% к диаметру
    private const double PulseDecaySeconds = 0.17;       // плавное затухание «подпрыгивания»

    // Автосворачивание в трей, когда музыка не играет.
    private const double AutoHideDelaySeconds = 0.4;     // лёгкая пауза, чтобы случайная пауза+плей не мигали
    private const double HideSlideOffset = 20.0;         // на сколько пикселей окно «оседает» при скрытии
    private const int FadeOutMs = 460;
    private const int FadeInMs = 1000;                   // мягкое «проявление» на возобновлении

    // Стили расширенного окна для «сквозного» оверлея (мышь проходит в игру под ним).
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExNoActivate = 0x08000000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private static readonly IntPtr HwndTopmost = new IntPtr(-1);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);


    private static readonly Brush PinActiveBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xAB, 0xFC));
    private static readonly Brush PinIdleBrush = new SolidColorBrush(Color.FromRgb(0xD2, 0xC2, 0xF7));
    private static readonly Brush PinActiveBackground = new SolidColorBrush(Color.FromArgb(0x3D, 0x8B, 0x5C, 0xF6));
    private static readonly Brush PinActiveBorder = new SolidColorBrush(Color.FromArgb(0x99, 0xA7, 0x8B, 0xFA));

    private readonly AppSettings _settings;
    private readonly MediaSessionService _media = new();
    private readonly BassReactor _bass = new();
    private readonly DispatcherTimer _topmostTimer = new();
    private readonly DispatcherTimer _autoHideTimer = new();
    private readonly Stopwatch _clock = new();
    private readonly Border[] _eqBars;

    private TrayIcon? _tray;
    private bool _allowClose;
    private bool _isPlaying;
    private bool _hasTimeline;
    private bool _isResizing;
    private double _resizeStartWidth;
    private double _resizeStartX;
    private TimeSpan _basePos;
    private TimeSpan _startT;
    private TimeSpan _endT;
    private string _artKey = "";
    private int _artRevision = -1;
    private bool _refreshRunning;
    private bool _refreshPending;
    private int _lastSeconds = -1;
    private double _eqTime;
    private bool _spinning;
    private long _lastFrameTicks;
    private double _pulse;
    private double _initialLeft;
    private double _initialTop;
    private double _scale = 1.0;
    private int _topmostMode = AppSettings.ModeExceptFullscreen;
    private bool _isClickThrough;
    private bool _clickThroughApplied;

    // Отключение «Оптимизации полного экрана» Windows для игр (режим 1, без хуков).
    private readonly HashSet<string> _fsoCheckedExes = new(StringComparer.OrdinalIgnoreCase);
    private IntPtr _lastFsoWindow;

    // Автоскрытие/показ по состоянию воспроизведения.
    private bool _hasMediaSnapshot;           // ждём первый снимок SMTC, чтобы не спрятаться раньше времени
    private bool _autoHidden;                 // окно скрыто именно из-за остановки музыки
    private bool _autoHideArmed = true;       // можно ли сейчас автоскрываться
    private long _idleSince;                  // момент, с которого музыка не играет
    private int _visibilityVersion;           // отменяет устаревшее скрытие, если музыка снова заиграла

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        _eqBars = new[] { Eq1, Eq2, Eq3, Eq4 };
        _topmostMode = settings.ResolveTopmostMode();

        Width = Math.Clamp(settings.Width, MinWindowWidth, MaxWindowWidth);
        Height = Width / Aspect;
        ApplyScale(Width / BaseWidth);
        PlaceWindow();
        ApplyEffectiveTopmost();

        SizeChanged += Window_SizeChanged;
        IsVisibleChanged += (_, _) => { if (IsVisible) ApplyEffectiveTopmost(); };
        ProgressTrack.SizeChanged += (_, _) => UpdateProgress();

        // Раз в ~350 мс проверяем, не вышло ли на передний план полноэкранное приложение.
        _topmostTimer.Interval = TimeSpan.FromMilliseconds(350);
        _topmostTimer.Tick += TopmostTimer_Tick;
        _topmostTimer.Start();

        // Следим, не остановилась ли музыка, чтобы плавно свернуться в трей.
        _autoHideTimer.Interval = TimeSpan.FromMilliseconds(200);
        _autoHideTimer.Tick += AutoHideTimer_Tick;
        _autoHideTimer.Start();

        // Анимация привязана к кадрам монитора (CompositionTarget.Rendering), а вращение обложки
        // идёт через WPF-анимацию RenderTransform — без таймера на 30 к/с и без «пролагивания».
        CompositionTarget.Rendering += OnRendering;
    }

    public async Task InitializeAsync()
    {
        _tray = new TrayIcon(_topmostMode, _settings.AutoHideOnStop, _settings.DisableFullscreenOptimizations);
        _tray.ToggleVisibility += OnTrayToggleVisibility;
        _tray.TopmostModeChanged += mode => Dispatcher.Invoke(() => SetTopmostMode(mode));
        _tray.DisableFullscreenOptimizationsToggled += enabled => Dispatcher.Invoke(() => SetDisableFullscreenOptimizations(enabled));
        _tray.AutoHideToggled += enabled => Dispatcher.Invoke(() => SetAutoHideOnStop(enabled));
        _tray.ExitRequested += () => Dispatcher.Invoke(ExitApp);

        SetPinVisual();
        ApplyEffectiveTopmost();
        _bass.Start();
        _media.Changed += OnMediaChanged;
        await _media.InitializeAsync();
        ScheduleRefresh();
    }

    /// <summary>Вызывается, когда пользователь запускает плеер повторно: показываем уже открытое окно.</summary>
    public void BringToFrontFromSecondInstance()
    {
        _autoHidden = false;
        _autoHideArmed = _isPlaying;
        _idleSince = 0;

        if (!IsVisible)
        {
            ShowWithFade(activate: true);
            return;
        }

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        CancelPendingHideFade();

        // Переустанавливаем Topmost, чтобы окно гарантированно поднялось поверх остальных
        // (если текущий режим это разрешает). Заодно применяем «сквозной» режим, если сейчас
        // на переднем плане полноэкранная игра.
        ApplyEffectiveTopmost();
        if (ComputeEffectiveTopmost())
        {
            Topmost = false;
            Topmost = true;
        }
        Activate();
        Focus();
    }

    private void PlaceWindow()
    {
        var workArea = SystemParameters.WorkArea;
        // По умолчанию — над областью уведомлений, в правом нижнем углу.
        double left = _settings.Left ?? (workArea.Right - Width - 24);
        double top = _settings.Top ?? (workArea.Bottom - Height - 24);

        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        if (!virtualScreen.IntersectsWith(new Rect(left, top, Math.Max(Width, 1), Math.Max(Height, 1))))
        {
            left = workArea.Right - Width - 24;
            top = workArea.Bottom - Height - 24;
        }

        // Окно не должно уезжать за край экрана (например, после смены разрешения).
        double minLeft = virtualScreen.Left;
        double maxLeft = Math.Max(minLeft, virtualScreen.Right - Width);
        double minTop = virtualScreen.Top;
        double maxTop = Math.Max(minTop, virtualScreen.Bottom - Height);

        _initialLeft = Math.Clamp(left, minLeft, maxLeft);
        _initialTop = Math.Clamp(top, minTop, maxTop);
        Left = _initialLeft;
        Top = _initialTop;
    }

    /// <summary>Повторно применяет стартовую позицию после Show(): Windows иногда
    /// переставляет окно без рамки и без кнопки на панели задач.</summary>
    public void ApplyInitialPosition()
    {
        Left = _initialLeft;
        Top = _initialTop;
    }

    // ==================== Режимы «поверх окон» ====================

    private bool IsForegroundFullscreen() => TryGetForegroundFullscreen(out _);

    private bool TryGetForegroundFullscreen(out IntPtr foregroundWindow)
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        return FullscreenDetector.TryGetForegroundFullscreenForWindow(handle, out foregroundWindow);
    }

    private bool ComputeEffectiveTopmost()
    {
        if (_topmostMode == AppSettings.ModeAlwaysOnTop) return true;
        if (_topmostMode == AppSettings.ModeExceptFullscreen) return !IsForegroundFullscreen();
        return false;
    }

    private void ApplyEffectiveTopmost()
    {
        // Режимы в полноэкранном приложении на этом же мониторе (игра/видео):
        //  1 «поверх всех окон» — плеер виден поверх игры, но становится «сквозным» для мыши:
        //    клики и движение уходят в игру, окно не активируется; вне полноэкранного — кликабелен.
        //  2 «поверх всех, кроме полноэкранных» — плеер не просто снимает Topmost (это само по
        //    себе оставляет его над не-topmost полноэкранным окном), а опускается прямо под
        //    полноэкранное окно в z-order — его не видно; плюс «сквозной» для мыши.
        IntPtr fullscreenWindow = IntPtr.Zero;
        bool fullscreen = _topmostMode != AppSettings.ModeNormal
                          && TryGetForegroundFullscreen(out fullscreenWindow);
        bool shouldTopmost = _topmostMode == AppSettings.ModeAlwaysOnTop
                           || (_topmostMode == AppSettings.ModeExceptFullscreen && !fullscreen);

        SetClickThrough(fullscreen);

        if (Topmost != shouldTopmost)
            Topmost = shouldTopmost;

        if (fullscreen && _topmostMode == AppSettings.ModeExceptFullscreen && fullscreenWindow != IntPtr.Zero)
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                // hWndInsertAfter = полноэкранное окно → наше окно встаёт сразу за ним (ниже него).
                SetWindowPos(handle, fullscreenWindow, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate);
            }
        }
        else if (fullscreen && _topmostMode == AppSettings.ModeAlwaysOnTop)
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                // Игра в полноэкранном режиме нередко сама является topmost-окном (CS2 и др.):
                // при активации она встаёт в начало topmost-слоя выше плеера, и одного флага
                // Topmost недостаточно. Поэтому на каждом тике таймера (350 мс) заново поднимаем
                // окно плеера наверх topmost-слоя — без активации, без фокуса и оставаясь
                // «сквозным» для мыши (WS_EX_TRANSPARENT | WS_EX_NOACTIVATE уже выставлены).
                SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate);
                EnsureFullscreenOptimizationOff(fullscreenWindow);
            }
        }
    }

    private void SetClickThrough(bool enabled)
    {
        if (_clickThroughApplied && _isClickThrough == enabled) return;

        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;

        int style = GetWindowLong(handle, GwlExStyle);
        int newStyle = enabled
            ? style | WsExTransparent | WsExNoActivate
            : style & ~(WsExTransparent | WsExNoActivate);

        if (newStyle != style)
        {
            SetWindowLong(handle, GwlExStyle, newStyle);
            SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0,
                SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        }

        _isClickThrough = enabled;
        _clickThroughApplied = true;
    }

    private void TopmostTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible) return;
        ApplyEffectiveTopmost();
    }

    private void SetTopmostMode(int mode, bool save = true)
    {
        _topmostMode = Math.Clamp(mode, AppSettings.ModeNormal, AppSettings.ModeExceptFullscreen);
        ApplyEffectiveTopmost();
        _tray?.SetTopmostMode(_topmostMode);
        SetPinVisual();

        if (save)
        {
            _settings.TopmostMode = _topmostMode;
            _settings.Topmost = null;
            _settings.Save();
        }
    }

    private void CycleTopmostMode()
    {
        int next = _topmostMode switch
        {
            AppSettings.ModeAlwaysOnTop => AppSettings.ModeExceptFullscreen,
            AppSettings.ModeExceptFullscreen => AppSettings.ModeNormal,
            _ => AppSettings.ModeAlwaysOnTop,
        };
        SetTopmostMode(next);
    }

    // ==================== Адаптивная векторная вёрстка ====================

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0) return;
        ApplyScale(e.NewSize.Width / BaseWidth);
        UpdateProgress();
    }

    /// <summary>
    /// Пересчитывает все размеры, отступы и кегли под текущую ширину окна.
    /// В отличие от Viewbox, элементы остаются «живыми» векторными примитивами
    /// и текстом: WPF рендерит их сразу в итоговом размере, без растровой подложки,
    /// поэтому при увеличении карточки нет мыла.
    /// </summary>
    private void ApplyScale(double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0) return;
        _scale = scale;

        // Карточка и её внутренние отступы
        Card.Margin = new Thickness(10 * scale);
        Card.CornerRadius = new CornerRadius(28 * scale);
        Card.BorderThickness = new Thickness(Math.Max(1.0, 1.2 * scale));
        Card.Padding = new Thickness(15 * scale, 11 * scale, 15 * scale, 8 * scale);
        TopSheen.Margin = new Thickness(34 * scale, 0, 34 * scale, 0);

        AmbientGlowA.Width = 190 * scale;
        AmbientGlowA.Height = 112 * scale;
        AmbientGlowA.Margin = new Thickness(-10 * scale, -8 * scale, 0, 0);
        AmbientGlowB.Width = 200 * scale;
        AmbientGlowB.Height = 112 * scale;
        AmbientGlowB.Margin = new Thickness(0, 0, -12 * scale, -2 * scale);

        // Сетка контента
        MainRow.Height = new GridLength(107 * scale);
        ProgressRow.Height = new GridLength(14 * scale);
        CoverCol.Width = new GridLength(98 * scale);
        GapCol.Width = new GridLength(14 * scale);

        // Круглая обложка: диаметр равен стороне исходного квадрата 98×98.
        double artSize = 98 * scale;
        double artBorder = Math.Max(1.0, 1.2 * scale);
        ArtBorder.Width = artSize;
        ArtBorder.Height = artSize;
        ArtBorder.CornerRadius = new CornerRadius(artSize / 2);
        ArtBorder.BorderThickness = new Thickness(artBorder);
        ArtFallbackOrb.Width = 82 * scale;
        ArtFallbackOrb.Height = 82 * scale;
        ArtFallbackGlyph.Width = 42 * scale;
        ArtFallbackGlyph.Height = 42 * scale;

        double artInner = Math.Max(0, artSize - 2 * artBorder);
        double artRadius = artInner / 2;
        ArtImage.Width = artInner;
        ArtImage.Height = artInner;
        ArtClip.Center = new Point(artRadius, artRadius);
        ArtClip.RadiusX = artRadius;
        ArtClip.RadiusY = artRadius;
        ArtRotate.CenterX = artRadius;
        ArtRotate.CenterY = artRadius;
        ArtSheen.CornerRadius = new CornerRadius(artRadius);
        ArtSheen.BorderThickness = new Thickness(Math.Max(1.0, 0.9 * scale));

        // Кольцо-подсветка вокруг обложки (чуть больше самой обложки).
        double haloSize = artSize + 12 * scale;
        BassHalo.Width = haloSize;
        BassHalo.Height = haloSize;
        BassHalo.StrokeThickness = Math.Max(1.2, 1.6 * scale);

        // Строки информации
        TopRow.Height = new GridLength(22 * scale);
        TitleRow.Height = new GridLength(24 * scale);
        ArtistRow.Height = new GridLength(16 * scale);
        ControlsRow.Height = new GridLength(38 * scale);

        TitleText.FontSize = 17 * scale;
        ArtistText.FontSize = 11.5 * scale;
        SourceText.FontSize = 8.5 * scale;
        TimeText.FontSize = 11 * scale;

        // Эквалайзер и чип источника
        EqCanvas.Width = 22 * scale;
        EqCanvas.Height = 13 * scale;
        EqCanvas.Margin = new Thickness(0, 0, 7 * scale, 0);
        for (int i = 0; i < _eqBars.Length; i++)
        {
            _eqBars[i].Width = 3.2 * scale;
            Canvas.SetLeft(_eqBars[i], i * 6.1 * scale);
            Canvas.SetBottom(_eqBars[i], 0);
        }
        UpdateEq(_eqTime, _isPlaying);

        SourceChip.Padding = new Thickness(7 * scale, 2 * scale, 8 * scale, 2 * scale);
        SourceChip.BorderThickness = new Thickness(Math.Max(1.0, scale));
        SourceDot.Width = 4.5 * scale;
        SourceDot.Height = 4.5 * scale;
        SourceDot.Margin = new Thickness(0, 0, 5 * scale, 0);

        // Кнопки окна
        double windowButton = 22 * scale;
        PinButton.Width = windowButton;
        PinButton.Height = windowButton;
        HideButton.Width = windowButton;
        HideButton.Height = windowButton;
        HideButton.Margin = new Thickness(2 * scale, 0, 2 * scale, 0);
        CloseButton.Width = windowButton;
        CloseButton.Height = windowButton;

        PinIcon.Width = 11.5 * scale;
        PinIcon.Height = 11.5 * scale;
        CollapseIcon.Width = 12 * scale;
        CollapseIcon.Height = 12 * scale;
        CollapseIcon.StrokeThickness = 1.9 * scale;
        CloseIcon.Width = 10 * scale;
        CloseIcon.Height = 10 * scale;
        CloseIcon.StrokeThickness = 1.9 * scale;

        // Транспорт
        PrevButton.Width = 30 * scale;
        PrevButton.Height = 30 * scale;
        NextButton.Width = 30 * scale;
        NextButton.Height = 30 * scale;
        PlayButton.Width = 38 * scale;
        PlayButton.Height = 38 * scale;
        PlayButton.Margin = new Thickness(6 * scale, 0, 6 * scale, 0);

        PrevIcon.Width = 13 * scale;
        PrevIcon.Height = 13 * scale;
        NextIcon.Width = 13 * scale;
        NextIcon.Height = 13 * scale;
        PlayIcon.Width = 15 * scale;
        PlayIcon.Height = 15 * scale;
        PauseIcon.Width = 13 * scale;
        PauseIcon.Height = 14 * scale;

        // Прогресс и уголок изменения размера
        ProgressTrack.Height = 4 * scale;
        double thumb = 8 * scale;
        ProgressThumb.Width = thumb;
        ProgressThumb.Height = thumb;

        ResizeGrip.Width = 28 * scale;
        ResizeGrip.Height = 28 * scale;
        GripIcon.Width = 9 * scale;
        GripIcon.Height = 9 * scale;
        GripIcon.Margin = new Thickness(0, 0, 16 * scale, 16 * scale);
        GripIcon.StrokeThickness = 1.5 * scale;

        SetPinVisual();
    }

    // ==================== Медиа ====================

    private void OnMediaChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(ScheduleRefresh));
            return;
        }
        ScheduleRefresh();
    }

    /// <summary>Запрашивает обновление UI. Запросы сериализуются: пока один снапшот
    /// читается (включая обложку), следующие схлопываются в один отложенный проход.
    /// Это исключает гонку, когда параллельный запрос успевал прочитать метаданные
    /// раньше, чем завершится чтение обложки, и затирал её пустым значением.</summary>
    private void ScheduleRefresh()
    {
        _refreshPending = true;
        if (_refreshRunning) return;
        _ = RunRefreshLoopAsync();
    }

    private async Task RunRefreshLoopAsync()
    {
        _refreshRunning = true;
        try
        {
            while (_refreshPending)
            {
                _refreshPending = false;
                try
                {
                    var snap = await _media.ReadSnapshotAsync();
                    ApplySnapshot(snap);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }
        finally
        {
            _refreshRunning = false;
            if (_refreshPending) _ = RunRefreshLoopAsync();
        }
    }

    private void ApplySnapshot(MediaSnapshot? s)
    {
        _hasMediaSnapshot = true;
        if (s == null)
        {
            if (_isPlaying) _idleSince = Stopwatch.GetTimestamp();
            _isPlaying = false;
            _hasTimeline = false;
            _lastSeconds = -1;

            TitleText.Text = "Ничего не играет";
            ArtistText.Text = "Запусти музыку — подхвачу автоматически";
            SourcePanel.Visibility = Visibility.Collapsed;
            SetArt("", null, -1);

            PlayButton.IsEnabled = false;
            PrevButton.IsEnabled = false;
            NextButton.IsEnabled = false;
            SetPlayState(false);
            StopSpin();
            ProgressHit.IsHitTestVisible = false;
            ProgressHit.Cursor = Cursors.Arrow;

            UpdateProgress();
            EqCanvas.Opacity = 0.4;
            return;
        }

        string title = Clean(s.Title);
        string artist = Clean(s.Artist);
        string album = Clean(s.Album);

        if (string.IsNullOrEmpty(title)) title = s.Source;
        if (string.IsNullOrEmpty(artist)) artist = album;
        else if (!string.IsNullOrEmpty(album) && !artist.Contains(album, StringComparison.OrdinalIgnoreCase))
            artist = $"{artist} · {album}";
        if (string.IsNullOrEmpty(artist)) artist = s.Source;

        TitleText.Text = title;
        ArtistText.Text = artist;
        SourceText.Text = s.Source.ToUpperInvariant();
        SourcePanel.Visibility = Visibility.Visible;
        SetArt(s.ArtKey, s.Art, s.ArtRevision);

        bool wasPlaying = _isPlaying;
        _isPlaying = s.Playing;
        if (_isPlaying)
        {
            _autoHideArmed = true;
            _idleSince = 0;
            CancelPendingHideFade();
            if (_autoHidden)
            {
                // Музыка снова заиграла после автосворачивания — плавно возвращаем окно
                // (без перехвата фокуса, чтобы не мешать игре/работе).
                _autoHidden = false;
                ShowWithFade(activate: false);
            }
        }
        else if (wasPlaying)
        {
            // Запоминаем только переход «играло → остановилось»: если плеер запустили
            // при уже стоящей на паузе музыке, окно остаётся на экране.
            _idleSince = Stopwatch.GetTimestamp();
        }

        _hasTimeline = s.HasTimeline;
        _startT = s.Start;
        _endT = s.End;
        _basePos = s.Position;
        _lastSeconds = -1;
        _clock.Restart();

        SetPlayState(_isPlaying);
        if (_isPlaying) StartSpin(); else StopSpin();
        PlayButton.IsEnabled = s.CanPlayPause;
        PrevButton.IsEnabled = s.CanPrev;
        NextButton.IsEnabled = s.CanNext;
        ProgressHit.IsHitTestVisible = s.CanSeek;
        ProgressHit.Cursor = s.CanSeek ? Cursors.Hand : Cursors.Arrow;
        EqCanvas.Opacity = _isPlaying ? 1.0 : 0.45;

        UpdateProgress();
    }

    private void SetPlayState(bool playing)
    {
        PlayIcon.Visibility = playing ? Visibility.Collapsed : Visibility.Visible;
        PauseIcon.Visibility = playing ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetArt(string? key, byte[]? bytes, int revision)
    {
        string artKey = key ?? "";
        if (bytes == null || bytes.Length == 0)
        {
            _artKey = artKey;
            _artRevision = revision;
            ArtImage.Source = null;
            ArtImage.Visibility = Visibility.Collapsed;
            ArtFallbackOrb.Visibility = Visibility.Visible;
            ArtFallbackGlyph.Visibility = Visibility.Visible;
            return;
        }

        if (_artKey == artKey && _artRevision == revision && ArtImage.Visibility == Visibility.Visible) return;

        try
        {
            var bmp = new BitmapImage();
            using (var ms = new MemoryStream(bytes))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                // Декодируем с запасом под максимальный размер карточки и HiDPI,
                // чтобы обложка оставалась чёткой при любом масштабе окна.
                bmp.DecodePixelWidth = CoverDecodeWidth;
                bmp.StreamSource = ms;
                bmp.EndInit();
            }
            bmp.Freeze();

            ArtImage.Source = bmp;
            ArtImage.Visibility = Visibility.Visible;
            ArtFallbackOrb.Visibility = Visibility.Collapsed;
            ArtFallbackGlyph.Visibility = Visibility.Collapsed;
            _artKey = artKey;
            _artRevision = revision;
        }
        catch
        {
            _artKey = artKey;
            _artRevision = revision;
            ArtImage.Source = null;
            ArtImage.Visibility = Visibility.Collapsed;
            ArtFallbackOrb.Visibility = Visibility.Visible;
            ArtFallbackGlyph.Visibility = Visibility.Visible;
        }
    }

    // ==================== Анимация (привязана к кадрам монитора) ====================

    /// <summary>Запускает вращение обложки-«пластинки» средствами WPF-анимации:
    /// анимация крутится на рендер-потоке и не зависит от занятости UI-потока.</summary>
    private void StartSpin()
    {
        if (_spinning) return;
        _spinning = true;

        // Берём текущий угол, если анимация уже была (или базовый, если стоим на паузе).
        double from = ArtRotate.Angle % 360.0;
        ArtRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        ArtRotate.Angle = from;

        var spin = new DoubleAnimation(from, from + 360.0, TimeSpan.FromSeconds(360.0 / ArtSpinDegreesPerSecond))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        ArtRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
    }

    /// <summary>Останавливает вращение, запоминая текущий угол (чтобы на паузе обложка замерла на месте).</summary>
    private void StopSpin()
    {
        if (!_spinning) return;
        _spinning = false;
        double current = ArtRotate.Angle % 360.0;
        ArtRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        ArtRotate.Angle = current;
    }

    /// <summary>Покадровый рендер: эквалайзер, прогресс и реакция на басы.
    /// Вращение обложки сюда не входит — им занимается WPF-анимация выше.</summary>
    private void OnRendering(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            _lastFrameTicks = 0;
            _pulse = 0;
            UpdatePulse(0);
            return;
        }

        long now = Stopwatch.GetTimestamp();
        double dt = _lastFrameTicks == 0
            ? 0
            : Math.Min(0.10, Math.Max(0, (now - _lastFrameTicks) / (double)Stopwatch.Frequency));
        _lastFrameTicks = now;

        if (dt > 0)
        {
            _eqTime += dt;
            UpdateEq(_eqTime, _isPlaying);

            // Импульс от сильного баса: подхватываем и плавно гасим.
            // Работает только когда играет музыка.
            double trigger = _isPlaying ? _bass.TakePulse() : 0;
            if (trigger > _pulse) _pulse = trigger;
            _pulse *= Math.Exp(-dt / PulseDecaySeconds);
            if (_pulse < 0.004) _pulse = 0;
            UpdatePulse(_pulse);
        }

        UpdateProgress();
    }

    // ==================== Плавное скрытие / показ (авто-трей) ====================

    private void AnimateWindow(double toOpacity, double toSlideY, int milliseconds, EasingMode opacityEase, EasingMode slideEase)
    {
        TimeSpan duration = TimeSpan.FromMilliseconds(milliseconds);
        BeginAnimation(OpacityProperty, new DoubleAnimation(toOpacity, duration)
        {
            EasingFunction = new CubicEase { EasingMode = opacityEase },
        });
        RootSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(toSlideY, duration)
        {
            EasingFunction = new CubicEase { EasingMode = slideEase },
        });
    }

    /// <summary>Плавно скрывает окно (затухание + лёгкий сдвиг вниз) и убирает его в трей.</summary>
    private async Task FadeOutAndHideAsync(bool auto)
    {
        int version = ++_visibilityVersion;
        AnimateWindow(0.0, HideSlideOffset, FadeOutMs, EasingMode.EaseIn, EasingMode.EaseIn);
        await Task.Delay(FadeOutMs + 30);
        if (version != _visibilityVersion || !IsVisible) return;

        Hide();
        if (auto) _autoHidden = true;

        // Пока окно скрыто, сбрасываем анимации и возвращаем базовые значения.
        BeginAnimation(OpacityProperty, null);
        RootSlide.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1.0;
        RootSlide.Y = 0.0;
    }

    /// <summary>Плавно показывает окно (из скрытого состояния): прозрачность 0→1 и подъём на место.
    /// <paramref name="activate"/> = false используется для автопоказа, чтобы не отбирать фокус.</summary>
    private void ShowWithFade(bool activate)
    {
        ++_visibilityVersion;
        BeginAnimation(OpacityProperty, null);
        RootSlide.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 0.0;
        RootSlide.Y = HideSlideOffset;

        bool previousShowActivated = ShowActivated;
        ShowActivated = activate;
        Show();
        ShowActivated = previousShowActivated;

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        ApplyEffectiveTopmost();
        // Появление: мягкий старт, плавное протекание и мягкое завершение (без резкого «щелчка»).
        AnimateWindow(1.0, 0.0, FadeInMs, EasingMode.EaseInOut, EasingMode.EaseInOut);

        if (activate)
        {
            Activate();
            Focus();
        }
    }

    /// <summary>Если музыка заиграла посреди затухания — отменяем скрытие и возвращаем окно.</summary>
    private void CancelPendingHideFade()
    {
        if (!IsVisible) return;
        if (Opacity >= 0.999 && RootSlide.Y <= 0.001) return;
        ++_visibilityVersion;
        AnimateWindow(1.0, 0.0, 300, EasingMode.EaseOut, EasingMode.EaseOut);
    }

    private void AutoHideTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible || _isResizing || !_hasMediaSnapshot) return;
        if (!_settings.AutoHideOnStop || _isPlaying || !_autoHideArmed)
        {
            _idleSince = 0;
            return;
        }

        // Сворачиваемся, только если музыка только что остановилась (переход «играло → пауза»).
        long idleSince = _idleSince;
        if (idleSince == 0) return;

        long now = Stopwatch.GetTimestamp();
        double idle = (now - idleSince) / (double)Stopwatch.Frequency;
        if (idle < AutoHideDelaySeconds) return;

        _autoHideArmed = false;
        _idleSince = 0;
        HideToTray(auto: true);
    }

    private void SetAutoHideOnStop(bool enabled, bool save = true)
    {
        _settings.AutoHideOnStop = enabled;
        _tray?.SetAutoHide(enabled);

        if (enabled)
        {
            _idleSince = 0;
            _autoHideArmed = IsVisible; // сработает после паузы; вручную скрытое окно не трогаем
        }
        else
        {
            _autoHideArmed = false;
            _idleSince = 0;
            CancelPendingHideFade();
        }

        if (save) _settings.Save();
    }

    /// <summary>
    /// Пока игра на полном экране в режиме 1, один раз отключает для её exe «Оптимизацию полного
    /// экрана» Windows, если она ещё не отключена. Без этого Windows 11 не рисует поверх игры
    /// обычные topmost-окна (хуки не используются: только флаг совместимости в HKCU, per-user,
    /// обратимо; применяется после полного перезапуска игры).
    /// </summary>
    private void EnsureFullscreenOptimizationOff(IntPtr fullscreenWindow)
    {
        if (!_settings.DisableFullscreenOptimizations || _tray == null) return;
        if (fullscreenWindow == IntPtr.Zero || fullscreenWindow == _lastFsoWindow) return;
        _lastFsoWindow = fullscreenWindow;

        if (!FullscreenOptimization.TryGetWindowProcess(fullscreenWindow, out string exePath, out string displayName))
            return;
        if (_fsoCheckedExes.Contains(exePath)) return;
        _fsoCheckedExes.Add(exePath);

        if (FullscreenOptimization.HasFlag(exePath)) return;
        if (!FullscreenOptimization.SetFlag(exePath)) return;

        var list = _settings.FullscreenOptimizationExes ??= new List<string>();
        if (!list.Exists(x => string.Equals(x, exePath, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(exePath);
            _settings.Save();
        }

        _tray.ShowBalloon("Stintik Player",
            $"Для «{displayName}» отключена оптимизация полного экрана, чтобы плеер был виден поверх игры. Полностью перезапустите игру — настройка применится при следующем запуске.");
    }

    private void SetDisableFullscreenOptimizations(bool enabled, bool save = true)
    {
        _settings.DisableFullscreenOptimizations = enabled;
        _tray?.SetDisableFullscreenOptimizations(enabled);
        _fsoCheckedExes.Clear();
        _lastFsoWindow = IntPtr.Zero;

        if (!enabled)
        {
            int restored = 0;
            var list = _settings.FullscreenOptimizationExes;
            if (list != null && list.Count > 0)
            {
                foreach (string exePath in list)
                    if (FullscreenOptimization.RemoveFlag(exePath)) restored++;
                list.Clear();
            }

            if (save) _settings.Save();
            if (restored > 0)
                _tray?.ShowBalloon("Stintik Player",
                    "Оптимизация полного экрана возвращена. Изменения вступят в силу после перезапуска игр.");
        }
        else
        {
            if (save) _settings.Save();
            ApplyEffectiveTopmost();
        }
    }

    /// <summary>«Подпрыгивание» обложки на басах: масштаб RenderTransform (без пересчёта layout)
    /// плюс короткая вспышка неонового кольца вокруг.</summary>
    private void UpdatePulse(double pulse)
    {
        if (pulse < 0) pulse = 0;
        else if (pulse > 1) pulse = 1;

        double s = 1.0 + PulseScaleAmount * pulse;
        ArtPulseScale.ScaleX = s;
        ArtPulseScale.ScaleY = s;

        if (pulse > 0.004)
        {
            BassHalo.Visibility = Visibility.Visible;
            BassHalo.Opacity = Math.Min(1.0, 0.95 * pulse);
            double hs = 1.0 + 0.22 * pulse;
            BassHaloScale.ScaleX = hs;
            BassHaloScale.ScaleY = hs;
        }
        else if (BassHalo.Visibility != Visibility.Collapsed)
        {
            BassHalo.Visibility = Visibility.Collapsed;
            BassHalo.Opacity = 0;
        }
    }

    private void UpdateEq(double t, bool playing)
    {
        for (int i = 0; i < _eqBars.Length; i++)
        {
            double h;
            if (playing)
            {
                double a = Math.Abs(Math.Sin(t * (5.2 + i * 0.9) + i * 1.4));
                double b = Math.Abs(Math.Sin(t * (9.1 + i * 0.35) + i * 2.3));
                h = (2.5 + (a * 0.72 + b * 0.28) * 9.0) * _scale;
            }
            else
            {
                h = 2.5 * _scale;
            }
            _eqBars[i].Height = h;
        }
    }

    private void UpdateProgress()
    {
        if (!_hasTimeline || _endT <= _startT)
        {
            ProgressFill.Width = 0;
            ProgressThumb.Visibility = Visibility.Collapsed;
            if (TimeText.Text != "0:00 / 0:00") TimeText.Text = "0:00 / 0:00";
            return;
        }

        TimeSpan dur = _endT - _startT;
        TimeSpan pos = (_basePos - _startT) + (_isPlaying ? _clock.Elapsed : TimeSpan.Zero);
        if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
        if (pos > dur) pos = dur;

        double ratio = dur.TotalMilliseconds <= 0 ? 0 : Math.Clamp(pos.TotalMilliseconds / dur.TotalMilliseconds, 0, 1);
        double trackWidth = ProgressTrack.ActualWidth;
        double fillWidth = trackWidth * ratio;
        ProgressFill.Width = fillWidth;

        double d = 8 * _scale;
        if (fillWidth > 0.5 && trackWidth > 0)
        {
            ProgressThumb.Visibility = Visibility.Visible;
            double left = Math.Clamp(fillWidth - d / 2, 0, Math.Max(0, trackWidth - d));
            ProgressThumb.Margin = new Thickness(left, 0, 0, 0);
        }
        else
        {
            ProgressThumb.Visibility = Visibility.Collapsed;
        }

        int sec = (int)pos.TotalSeconds;
        if (sec != _lastSeconds)
        {
            _lastSeconds = sec;
            TimeText.Text = $"{Fmt(pos)} / {Fmt(dur)}";
        }
    }

    // ==================== Кнопки управления ====================

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var s = _media.Session;
            if (s == null) return;
            bool ok = await s.TryTogglePlayPauseAsync();
            if (ok)
            {
                await Task.Delay(90);
                ScheduleRefresh();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var s = _media.Session;
            if (s == null) return;
            await s.TrySkipPreviousAsync();
            await Task.Delay(160);
            ScheduleRefresh();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var s = _media.Session;
            if (s == null) return;
            await s.TrySkipNextAsync();
            await Task.Delay(160);
            ScheduleRefresh();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async void Progress_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_hasTimeline || _endT <= _startT) return;

        var s = _media.Session;
        if (s == null) return;

        double x = e.GetPosition(ProgressTrack).X;
        double ratio = Math.Clamp(x / Math.Max(1, ProgressTrack.ActualWidth), 0, 1);
        TimeSpan dur = _endT - _startT;
        TimeSpan target = _startT + TimeSpan.FromTicks((long)(dur.Ticks * ratio));

        try
        {
            bool ok = await s.TryChangePlaybackPositionAsync(target.Ticks);
            if (ok)
            {
                _basePos = target;
                _clock.Restart();
                _lastSeconds = -1;
                UpdateProgress();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    // ==================== Перетаскивание и масштаб ====================

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        try
        {
            DragMove();
        }
        catch
        {
            // DragMove может бросить исключение, если кнопка мыши уже отпущена
        }
        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Save();
    }

    private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isResizing = true;
        _resizeStartWidth = Width;
        _resizeStartX = e.GetPosition(this).X;
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void Grip_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isResizing) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndResize(sender);
            return;
        }

        double dx = e.GetPosition(this).X - _resizeStartX;
        double newWidth = Math.Clamp(_resizeStartWidth + dx, MinWindowWidth, MaxWindowWidth);
        Width = newWidth;
        Height = newWidth / Aspect;
    }

    private void Grip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isResizing) EndResize(sender);
        e.Handled = true;
    }

    private void EndResize(object sender)
    {
        _isResizing = false;
        (sender as UIElement)?.ReleaseMouseCapture();
        _settings.Width = Width;
        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Save();
    }

    // ==================== Кнопки окна / трей ====================

    private void PinButton_Click(object sender, RoutedEventArgs e) => CycleTopmostMode();

    private void SetPinVisual()
    {
        bool active = _topmostMode != AppSettings.ModeNormal;
        PinButton.Foreground = active ? PinActiveBrush : PinIdleBrush;
        PinButton.Background = active ? PinActiveBackground : Brushes.Transparent;
        PinButton.BorderBrush = active ? PinActiveBorder : Brushes.Transparent;
        PinButton.BorderThickness = active ? new Thickness(Math.Max(1.0, _scale)) : new Thickness(0);
        PinButton.Opacity = _topmostMode == AppSettings.ModeNormal ? 0.82 : 1.0;
        PinButton.ToolTip = _topmostMode switch
        {
            AppSettings.ModeAlwaysOnTop => "Режим: поверх всех окон\nВ полноэкранных играх — виден, мышь проходит сквозь\nКлик — сменить режим",
            AppSettings.ModeExceptFullscreen => "Режим: поверх всех, кроме полноэкранных\nВ полноэкранных играх скрыт\nКлик — сменить режим",
            _ => "Режим: не поверх окон\nКлик — сменить режим",
        };
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => ExitApp();

    private void HideToTray(bool auto = false)
    {
        if (!auto)
        {
            // Ручное сворачивание: окно не должно само открываться при возобновлении музыки.
            _autoHidden = false;
            _autoHideArmed = false;
            _idleSince = 0;
        }

        SaveSettings();
        if (!IsVisible) return;

        _ = FadeOutAndHideAsync(auto);

        if (!auto && !_settings.HideHintShown)
        {
            _settings.HideHintShown = true;
            _settings.Save();
            _tray?.ShowBalloon("Stintik Player", "Плеер свёрнут в трей. Кликни по иконке, чтобы вернуть его на экран.");
        }
    }

    private void OnTrayToggleVisibility()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(OnTrayToggleVisibility);
            return;
        }

        if (IsVisible)
        {
            HideToTray();
        }
        else
        {
            _autoHidden = false;
            _autoHideArmed = _isPlaying;
            _idleSince = 0;
            ShowWithFade(activate: true);
        }
    }

    private void ExitApp()
    {
        _allowClose = true;
        SaveSettings();
        _topmostTimer.Stop();
        _autoHideTimer.Stop();
        CompositionTarget.Rendering -= OnRendering;
        try { _bass.Dispose(); } catch { }
        try { _media.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
        Close();
        Application.Current.Shutdown();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        SaveSettings();
    }

    private void SaveSettings()
    {
        if (double.IsFinite(Left)) _settings.Left = Left;
        if (double.IsFinite(Top)) _settings.Top = Top;
        if (double.IsFinite(Width)) _settings.Width = Width;
        _settings.TopmostMode = _topmostMode;
        _settings.Topmost = null;
        _settings.Save();
    }

    // ==================== Утилиты ====================

    private static string Clean(string? value) => value?.Trim() ?? "";

    private static string Fmt(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }
}
