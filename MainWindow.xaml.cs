using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace StintikPlayer;

public partial class MainWindow : Window
{
    private const double Aspect = 2.75; // 440 x 160
    private const double MinWindowWidth = 330;
    private const double MaxWindowWidth = 880;
    private const double TrackWidth = 390;

    private static readonly Brush PinActiveBrush = new SolidColorBrush(Color.FromRgb(0xC4, 0xB5, 0xFD));
    private static readonly Brush PinIdleBrush = new SolidColorBrush(Color.FromArgb(0xA6, 0xFF, 0xFF, 0xFF));

    private readonly AppSettings _settings;
    private readonly MediaSessionService _media = new();
    private readonly DispatcherTimer _timer = new();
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
    private int _refreshVersion;
    private int _lastSeconds = -1;
    private double _eqTime;
    private double _initialLeft;
    private double _initialTop;

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        _eqBars = new[] { Eq1, Eq2, Eq3, Eq4 };

        Width = Math.Clamp(settings.Width, MinWindowWidth, MaxWindowWidth);
        Height = Width / Aspect;
        Topmost = settings.Topmost;
        PlaceWindow();

        _timer.Interval = TimeSpan.FromMilliseconds(60);
        _timer.Tick += OnTick;
        _timer.Start();
    }

    public async Task InitializeAsync()
    {
        _tray = new TrayIcon(Topmost);
        _tray.ToggleVisibility += OnTrayToggleVisibility;
        _tray.ToggleTopmost += () => Dispatcher.Invoke(() => ToggleTopmost(!Topmost));
        _tray.ExitRequested += () => Dispatcher.Invoke(ExitApp);

        SetPinVisual();
        _media.Changed += OnMediaChanged;
        await _media.InitializeAsync();
        await RefreshAsync();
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

    // ==================== Медиа ====================

    private void OnMediaChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => _ = RefreshAsync()));
            return;
        }
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        int version = ++_refreshVersion;
        try
        {
            var snap = await _media.ReadSnapshotAsync();
            if (version != _refreshVersion) return;
            ApplySnapshot(snap);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private void ApplySnapshot(MediaSnapshot? s)
    {
        if (s == null)
        {
            _isPlaying = false;
            _hasTimeline = false;
            _lastSeconds = -1;

            TitleText.Text = "Ничего не играет";
            ArtistText.Text = "Запусти музыку — подхвачу автоматически";
            SourcePanel.Visibility = Visibility.Collapsed;
            SetArt(null, null);
            _artKey = "";

            PlayButton.IsEnabled = false;
            PrevButton.IsEnabled = false;
            NextButton.IsEnabled = false;
            PlayButton.Content = Glyph(0xE768);

            ProgressFill.Width = 0;
            TimeText.Text = "";
            ProgressHit.IsHitTestVisible = false;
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
        SetArt(s.ArtKey, s.Art);

        _isPlaying = s.Playing;
        _hasTimeline = s.HasTimeline;
        _startT = s.Start;
        _endT = s.End;
        _basePos = s.Position;
        _lastSeconds = -1;
        _clock.Restart();

        PlayButton.Content = Glyph(_isPlaying ? 0xE769 : 0xE768);
        PlayButton.IsEnabled = s.CanPlayPause;
        PrevButton.IsEnabled = s.CanPrev;
        NextButton.IsEnabled = s.CanNext;
        ProgressHit.IsHitTestVisible = s.CanSeek;
        EqCanvas.Opacity = _isPlaying ? 1.0 : 0.45;

        UpdateProgress();
    }

    private void SetArt(string? key, byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0)
        {
            _artKey = key ?? "";
            ArtImageHost.Background = null;
            ArtImageHost.Visibility = Visibility.Collapsed;
            ArtFallbackGlyph.Visibility = Visibility.Visible;
            return;
        }

        if (_artKey == (key ?? "") && ArtImageHost.Visibility == Visibility.Visible) return;

        try
        {
            var bmp = new BitmapImage();
            using (var ms = new MemoryStream(bytes))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.DecodePixelWidth = 260;
                bmp.StreamSource = ms;
                bmp.EndInit();
            }
            bmp.Freeze();

            ArtImageHost.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
            ArtImageHost.Visibility = Visibility.Visible;
            ArtFallbackGlyph.Visibility = Visibility.Collapsed;
            _artKey = key ?? "";
        }
        catch
        {
            _artKey = key ?? "";
            ArtImageHost.Background = null;
            ArtImageHost.Visibility = Visibility.Collapsed;
            ArtFallbackGlyph.Visibility = Visibility.Visible;
        }
    }

    // ==================== Таймер / анимация ====================

    private void OnTick(object? sender, EventArgs e)
    {
        if (!IsVisible) return;
        _eqTime += 0.06;
        UpdateEq(_eqTime, _isPlaying);
        UpdateProgress();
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
                h = 2.5 + (a * 0.72 + b * 0.28) * 9.0;
            }
            else
            {
                h = 2.5;
            }
            _eqBars[i].Height = h;
        }
    }

    private void UpdateProgress()
    {
        if (!_hasTimeline || _endT <= _startT)
        {
            ProgressFill.Width = 0;
            if (TimeText.Text != "0:00 / 0:00") TimeText.Text = "0:00 / 0:00";
            return;
        }

        TimeSpan dur = _endT - _startT;
        TimeSpan pos = (_basePos - _startT) + (_isPlaying ? _clock.Elapsed : TimeSpan.Zero);
        if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
        if (pos > dur) pos = dur;

        double ratio = dur.TotalMilliseconds <= 0 ? 0 : Math.Clamp(pos.TotalMilliseconds / dur.TotalMilliseconds, 0, 1);
        ProgressFill.Width = TrackWidth * ratio;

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
                await RefreshAsync();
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
            await RefreshAsync();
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
            await RefreshAsync();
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

    private void PinButton_Click(object sender, RoutedEventArgs e) => ToggleTopmost(!Topmost);

    private void ToggleTopmost(bool value)
    {
        Topmost = value;
        _settings.Topmost = value;
        _tray?.SetTopmostChecked(value);
        SetPinVisual();
        _settings.Save();
    }

    private void SetPinVisual()
    {
        PinButton.Foreground = Topmost ? PinActiveBrush : PinIdleBrush;
        PinButton.Background = Topmost
            ? new SolidColorBrush(Color.FromArgb(0x33, 0xA7, 0x8B, 0xFA))
            : Brushes.Transparent;
        PinButton.ToolTip = Topmost ? "Поверх всех окон: вкл" : "Поверх всех окон: выкл";
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => ExitApp();

    private void HideToTray()
    {
        SaveSettings();
        Hide();
        if (!_settings.HideHintShown)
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
            SaveSettings();
            Hide();
        }
        else
        {
            Show();
            Activate();
        }
    }

    private void ExitApp()
    {
        _allowClose = true;
        SaveSettings();
        _timer.Stop();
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
        _settings.Topmost = Topmost;
        _settings.Save();
    }

    // ==================== Утилиты ====================

    private static string Glyph(int code) => char.ConvertFromUtf32(code);

    private static string Clean(string? value) => value?.Trim() ?? "";

    private static string Fmt(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }
}
