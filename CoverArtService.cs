using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace StintikPlayer;

/// <summary>
/// Ищет обложку трека в каталоге Яндекс Музыки через публичный поиск
/// (https://api.music.yandex.net/search) — работает без токена и авторизации.
/// Результаты сопоставляются по названию, исполнителям и альбому, чтобы не подставить чужую обложку.
/// </summary>
public sealed class CoverArtService : IDisposable
{
    private static readonly HttpClient Http = CreateHttpClient();

    private readonly Dictionary<string, CacheEntry> _cache = new();

    private sealed class CacheEntry
    {
        public byte[]? Bytes;
        public DateTime AtUtc;
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "ru,en;q=0.8");
        return client;
    }

    /// <summary>Возвращает байты обложки или null, если надёжного совпадения не нашлось.</summary>
    public async Task<byte[]?> FindCoverAsync(string title, string artist, string album, CancellationToken ct = default)
    {
        title = (title ?? "").Trim();
        artist = (artist ?? "").Trim();
        album = (album ?? "").Trim();
        if (title.Length == 0) return null;

        string cacheKey = title.ToLowerInvariant() + "|" + artist.ToLowerInvariant();
        lock (_cache)
        {
            if (_cache.TryGetValue(cacheKey, out var hit) && DateTime.UtcNow - hit.AtUtc < TimeSpan.FromMinutes(15))
                return hit.Bytes;
        }

        byte[]? result = null;
        try
        {
            foreach (var query in BuildQueries(title, artist))
            {
                string? coverUrl = await FindCoverUrlAsync(query, title, artist, album, ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(coverUrl)) continue;
                result = await DownloadAsync(coverUrl, ct).ConfigureAwait(false);
                if (result != null) break;
            }
        }
        catch (OperationCanceledException)
        {
            // Отмена (смена трека / закрытие) не должна кэшироваться как «обложки нет».
            if (ct.IsCancellationRequested) throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("CoverArtService: " + ex);
        }

        lock (_cache)
        {
            if (_cache.Count > 50) _cache.Clear();
            _cache[cacheKey] = new CacheEntry { Bytes = result, AtUtc = DateTime.UtcNow };
        }
        return result;
    }

    private static List<string> BuildQueries(string title, string artist)
    {
        var list = new List<string>();
        if (artist.Length > 0) list.Add($"{artist} {title}");

        string? firstArtist = ArtistTokens(artist).FirstOrDefault();
        if (!string.IsNullOrEmpty(firstArtist))
        {
            string q = $"{firstArtist} {title}";
            if (!list.Contains(q)) list.Add(q);
        }

        string? lastResort = title;
        if (!list.Contains(lastResort)) list.Add(lastResort);
        return list;
    }

    private static async Task<string?> FindCoverUrlAsync(string query, string title, string artist, string album, CancellationToken ct)
    {
        string url = "https://api.music.yandex.net/search?text=" + Uri.EscapeDataString(query) + "&type=all&page=0";
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

        if (!doc.RootElement.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object)
            return null;

        string normTitle = Normalize(title);
        string normAlbum = Normalize(album);
        var artistTokens = ArtistTokens(artist);
        var candidates = new List<(double Score, string Cover)>();

        if (result.TryGetProperty("tracks", out var tracks) &&
            tracks.TryGetProperty("results", out var trackArray) &&
            trackArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var track in trackArray.EnumerateArray())
            {
                string cover = PickCover(track);
                if (cover.Length == 0) continue;

                string candTitle = GetString(track, "title");
                string candArtist = JoinArtists(track);
                string candAlbum = "";
                if (track.TryGetProperty("albums", out var albums) && albums.ValueKind == JsonValueKind.Array && albums.GetArrayLength() > 0)
                {
                    var firstAlbum = albums[0];
                    candAlbum = GetString(firstAlbum, "title");
                }

                double score = Score(candTitle, candArtist, candAlbum, normTitle, normAlbum, artistTokens);
                if (score > 0) candidates.Add((score, cover));
            }
        }

        if (result.TryGetProperty("albums", out var albumsResult) &&
            albumsResult.TryGetProperty("results", out var albumArray) &&
            albumArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in albumArray.EnumerateArray())
            {
                string cover = PickCover(item);
                if (cover.Length == 0) continue;

                string candTitle = GetString(item, "title");
                string candArtist = JoinArtists(item);
                // Если у трека и у альбома одинаковое название, это один и тот же релиз;
                // альбомам даём чуть меньший вес, чем точному совпадению трека.
                double score = Score(candTitle, candArtist, candTitle, normTitle, normAlbum, artistTokens) - 0.25;
                if (score > 0) candidates.Add((score, cover));
            }
        }

        var best = candidates.OrderByDescending(c => c.Score).FirstOrDefault();
        return best.Cover != null && best.Score >= 9.0 ? best.Cover : null;
    }

    private static double Score(
        string candTitle,
        string candArtist,
        string candAlbum,
        string normTitle,
        string normAlbum,
        List<string> artistTokens)
    {
        string title = Normalize(candTitle);
        if (title.Length == 0 || normTitle.Length == 0) return -1;

        double titleScore;
        if (title == normTitle) titleScore = 10;
        else if (title.Length >= 4 && normTitle.Length >= 4 && (title.Contains(normTitle) || normTitle.Contains(title))) titleScore = 6;
        else return -1;

        double artistScore = 0;
        if (artistTokens.Count > 0)
        {
            var candTokens = ArtistTokens(candArtist);
            if (candTokens.Count == 0) return -1;

            int matched = artistTokens.Count(a => candTokens.Any(c => ArtistMatch(a, c)));
            if (matched == 0) return -1;
            artistScore = 7.0 * matched / artistTokens.Count;
        }

        double albumScore = 0;
        string candAlbumNorm = Normalize(candAlbum);
        if (normAlbum.Length > 0 && candAlbumNorm.Length > 0 && candAlbumNorm == normAlbum)
            albumScore = 2;

        return titleScore + artistScore + albumScore;
    }

    private static List<string> ArtistTokens(string artist)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(artist)) return result;

        string prepared = artist.ToLowerInvariant()
            .Replace("feat.", ",").Replace("feat ", ",")
            .Replace("ft.", ",").Replace(" ft ", ",")
            .Replace("&", ",").Replace(";", ",").Replace("/", ",").Replace("|", ",");

        foreach (var part in prepared.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string token = Normalize(part);
            if (token.Length >= 2 && !result.Contains(token)) result.Add(token);
        }
        return result;
    }

    private static bool ArtistMatch(string a, string b)
    {
        if (a == b) return true;
        if (a.Length >= 4 && b.Length >= 4 && (a.Contains(b) || b.Contains(a))) return true;
        return false;
    }

    private static string JoinArtists(JsonElement obj)
    {
        if (!obj.TryGetProperty("artists", out var artists) || artists.ValueKind != JsonValueKind.Array)
            return "";
        var names = new List<string>();
        foreach (var artist in artists.EnumerateArray())
        {
            string name = GetString(artist, "name");
            if (name.Length > 0) names.Add(name);
        }
        return string.Join(", ", names);
    }

    private static string PickCover(JsonElement obj)
    {
        string cover = BuildCoverUrl(GetString(obj, "coverUri"));
        if (cover.Length > 0) return cover;

        if (obj.TryGetProperty("albums", out var albums) && albums.ValueKind == JsonValueKind.Array && albums.GetArrayLength() > 0)
        {
            cover = BuildCoverUrl(GetString(albums[0], "coverUri"));
            if (cover.Length > 0) return cover;
        }

        cover = BuildCoverUrl(GetString(obj, "ogImage"));
        if (cover.Length > 0) return cover;

        if (obj.TryGetProperty("ogImage", out var og) && og.ValueKind == JsonValueKind.Object)
        {
            string fromObj = BuildCoverUrl(GetString(og, "orig"));
            if (fromObj.Length > 0) return fromObj;
        }

        return "";
    }

    private static string BuildCoverUrl(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string url = raw.Trim().Replace("%%", "1000x1000");
        if (url.StartsWith("//", StringComparison.Ordinal)) url = "https:" + url;
        else if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
        return url;
    }

    private static string GetString(JsonElement obj, string property)
    {
        if (obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty(property, out var value) &&
            value.ValueKind == JsonValueKind.String)
            return value.GetString() ?? "";
        return "";
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var sb = new System.Text.StringBuilder(value.Length);
        bool lastSpace = true;
        foreach (char ch in value.ToLowerInvariant())
        {
            char c = ch == 'ё' ? 'е' : ch;
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                sb.Append(' ');
                lastSpace = true;
            }
        }
        return sb.ToString().Trim();
    }

    private static async Task<byte[]?> DownloadAsync(string url, CancellationToken ct)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        if (response.Content.Headers.ContentLength is > 8 * 1024 * 1024) return null;

        byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        return bytes.Length is > 256 and < 8 * 1024 * 1024 ? bytes : null;
    }

    public void Dispose()
    {
        lock (_cache) _cache.Clear();
    }
}
