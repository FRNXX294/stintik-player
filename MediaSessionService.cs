using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace StintikPlayer;

public sealed class MediaSnapshot
{
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Album { get; init; } = "";
    public string Source { get; init; } = "Медиа";
    public string ArtKey { get; init; } = "";
    public byte[]? Art { get; init; }
    public bool Playing { get; init; }
    public bool HasTimeline { get; init; }
    public bool CanSeek { get; init; }
    public TimeSpan Start { get; init; }
    public TimeSpan End { get; init; }
    public TimeSpan Position { get; init; }
    public bool CanPrev { get; init; }
    public bool CanNext { get; init; }
    public bool CanPlayPause { get; init; }
}

/// <summary>
/// Читает информацию о текущем медиа-потоке через Windows SMTC
/// (GlobalSystemMediaTransportControls). Работает с Яндекс Музыкой,
/// Spotify, браузерами и любым другим плеером, отдающим метаданные в Windows.
/// </summary>
public sealed class MediaSessionService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private string _artKey = "";
    private byte[]? _artBytes;

    public event Action? Changed;

    public GlobalSystemMediaTransportControlsSession? Session => _session;

    public async Task InitializeAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => SwitchSession(SelectSession());
            _manager.SessionsChanged += (_, _) => SwitchSession(SelectSession());
            SwitchSession(SelectSession());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("MediaSessionService init failed: " + ex);
        }
    }

    private GlobalSystemMediaTransportControlsSession? SelectSession()
    {
        if (_manager == null) return null;
        try
        {
            var current = _manager.GetCurrentSession();
            if (current != null)
            {
                // Если текущая сессия поставлена на паузу, но что-то другое играет —
                // показываем то, что реально звучит.
                try
                {
                    var st = current.GetPlaybackInfo()?.PlaybackStatus;
                    if (st == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        return current;
                }
                catch
                {
                    return current;
                }

                var playing = _manager.GetSessions().FirstOrDefault(s =>
                {
                    try
                    {
                        return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    }
                    catch
                    {
                        return false;
                    }
                });
                return playing ?? current;
            }

            return _manager.GetSessions().FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private void SwitchSession(GlobalSystemMediaTransportControlsSession? next)
    {
        if (ReferenceEquals(next, _session))
        {
            RaiseChanged();
            return;
        }

        _session = next;
        _artKey = "";
        _artBytes = null;

        // Если сменился источник, но какая-то сессия ещё не отдала метаданные,
        // через мгновение попробуем выбрать снова.
        if (next == null && _manager != null)
        {
            _ = Task.Delay(600).ContinueWith(t =>
            {
                if (_manager == null) return;
                var later = SelectSession();
                if (later != null) SwitchSession(later);
            }, TaskScheduler.Default);
        }

        if (next != null)
        {
            next.MediaPropertiesChanged += (_, _) => RaiseChanged();
            next.PlaybackInfoChanged += (_, _) => RaiseChanged();
            next.TimelinePropertiesChanged += (_, _) => RaiseChanged();
        }

        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke();

    public async Task<MediaSnapshot?> ReadSnapshotAsync()
    {
        var session = _session;
        if (session == null) return null;

        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            var info = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            var controls = info?.Controls;

            string title = props?.Title ?? "";
            string artist = props?.Artist ?? "";
            if (string.IsNullOrWhiteSpace(artist)) artist = props?.AlbumArtist ?? "";
            string album = props?.AlbumTitle ?? "";

            string aumid = "";
            try { aumid = session.SourceAppUserModelId ?? ""; } catch { }
            string source = FormatSource(aumid);

            string key = $"{title}|{artist}|{album}|{source}";
            if (key != _artKey)
            {
                _artKey = key;
                _artBytes = await ReadThumbnailAsync(props?.Thumbnail);
            }

            var status = info?.PlaybackStatus ?? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
            var start = timeline?.StartTime ?? TimeSpan.Zero;
            var end = timeline?.EndTime ?? TimeSpan.Zero;
            var position = timeline?.Position ?? TimeSpan.Zero;
            bool hasTimeline = end > start;

            return new MediaSnapshot
            {
                Title = title,
                Artist = artist,
                Album = album,
                Source = source,
                ArtKey = key,
                Art = _artBytes,
                Playing = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                HasTimeline = hasTimeline,
                CanSeek = hasTimeline && controls?.IsPlaybackPositionEnabled == true,
                Start = start,
                End = end,
                Position = position,
                CanPrev = controls?.IsPreviousEnabled == true,
                CanNext = controls?.IsNextEnabled == true,
                CanPlayPause = controls?.IsPlayPauseToggleEnabled == true
                               || controls?.IsPlayEnabled == true
                               || controls?.IsPauseEnabled == true,
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("ReadSnapshotAsync failed: " + ex);
            return null;
        }
    }

    private static async Task<byte[]?> ReadThumbnailAsync(IRandomAccessStreamReference? reference)
    {
        if (reference == null) return null;

        IRandomAccessStreamWithContentType? stream = null;
        DataReader? reader = null;
        try
        {
            stream = await reference.OpenReadAsync();
            if (stream == null || stream.Size == 0 || stream.Size > 8 * 1024 * 1024) return null;

            reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[(int)stream.Size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch
        {
            return null;
        }
        finally
        {
            reader?.Dispose();
            stream?.Dispose();
        }
    }

    private static string FormatSource(string aumid)
    {
        string s = (aumid ?? "").ToLowerInvariant();

        if (s.Contains("yandex")) return "Яндекс Музыка";
        if (s.Contains("spotify")) return "Spotify";
        if (s.Contains("zune") || s.Contains("mediaplayer") || s.Contains("media player")) return "Media Player";
        if (s.Contains("chrome")) return "Chrome";
        if (s.Contains("msedge") || s.Contains("microsoftedge")) return "Edge";
        if (s.Contains("firefox")) return "Firefox";
        if (s.Contains("opera")) return "Opera";
        if (s.Contains("brave")) return "Brave";
        if (s.Contains("vivaldi")) return "Vivaldi";
        if (s.Contains("vlc")) return "VLC";
        if (s.Contains("aimp")) return "AIMP";
        if (s.Contains("foobar")) return "foobar2000";
        if (s.Contains("musicbee")) return "MusicBee";
        if (s.Contains("telegram")) return "Telegram";
        if (string.IsNullOrWhiteSpace(aumid)) return "Медиа";

        string head = aumid.Split('_')[0];
        int cut = head.LastIndexOfAny(new[] { '\\', '!', '/' });
        if (cut >= 0 && cut < head.Length - 1) head = head[(cut + 1)..];
        head = head.Replace('.', ' ').Trim();
        return string.IsNullOrWhiteSpace(head) ? "Медиа" : head;
    }

    public void Dispose()
    {
        try
        {
            if (_session != null)
            {
                _session = null;
            }
            if (_manager != null)
            {
                _manager = null;
            }
        }
        catch
        {
            // ignore
        }
    }
}
