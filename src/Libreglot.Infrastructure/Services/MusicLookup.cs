using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;

namespace Libreglot.Infrastructure.Services;

/// <summary>
/// <see cref="IMusicLookup"/> over public endpoints that need no key: the LRCLIB API (https://lrclib.net, free and
/// open lyrics), YouTube's oEmbed and search page, and Spotify's public track page.
/// </summary>
internal sealed partial class MusicLookup(HttpClient http) : IMusicLookup
{
    public async Task<IReadOnlyList<LyricsMatch>> SearchLyricsAsync(string query, CancellationToken ct = default)
    {
        var url = $"https://lrclib.net/api/search?q={Uri.EscapeDataString(query)}";
        // LRCLIB is sometimes slow for a moment; a second try usually answers.
        using var doc = await GetJsonAsync(url, ct) ?? await GetJsonAsync(url, ct);
        if (doc?.RootElement.ValueKind != JsonValueKind.Array) return [];

        var matches = new List<LyricsMatch>();
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (Text(e, "syncedLyrics") is not { Length: > 0 } synced) continue;
            matches.Add(new LyricsMatch(
                e.TryGetProperty("id", out var id) && id.TryGetInt64(out var n) ? n : 0,
                Text(e, "trackName") ?? "", Text(e, "artistName") ?? "", Text(e, "albumName") ?? "",
                e.TryGetProperty("duration", out var d) && d.TryGetDouble(out var s) ? s : 0,
                synced));
        }
        // The same recording is often uploaded several times; keep one per title, artist and length.
        return matches.DistinctBy(m => (m.Title.ToLowerInvariant(), m.Artist.ToLowerInvariant(), Math.Round(m.DurationSeconds))).Take(8).ToList();
    }

    public async Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default)
    {
        var url = $"https://www.youtube.com/oembed?format=json&url={Uri.EscapeDataString("https://www.youtube.com/watch?v=" + videoId)}";
        using var doc = await GetJsonAsync(url, ct);
        return doc is null ? null : new VideoInfo(Text(doc.RootElement, "title") ?? "", Text(doc.RootElement, "author_name") ?? "");
    }

    public async Task<string?> GetSpotifyTrackAsync(string trackId, CancellationToken ct = default)
    {
        var html = await GetTextAsync($"https://open.spotify.com/track/{trackId}", ct);
        if (html is null) return null;
        // og:description is "Artist · Album · Song · 1970".
        var title = Meta(html, "og:title");
        var artist = Meta(html, "og:description")?.Split('·')[0].Trim();
        if (title is not null) return artist is { Length: > 0 } ? $"{artist} {title}" : title;
        return PageTitle().Match(html) is { Success: true } m ? $"{WebUtility.HtmlDecode(m.Groups[2].Value)} {WebUtility.HtmlDecode(m.Groups[1].Value)}" : null;
    }

    public async Task<IReadOnlyList<string>> FindYouTubeVideosAsync(string query, CancellationToken ct = default)
    {
        var html = await GetTextAsync($"https://www.youtube.com/results?search_query={Uri.EscapeDataString(query)}", ct);
        if (html is null) return [];
        return VideoId().Matches(html).Select(m => m.Groups[1].Value).Distinct().Take(10).ToList();
    }

    public async Task<IReadOnlyList<VideoResult>> SearchYouTubeAsync(string query, CancellationToken ct = default)
    {
        var html = await GetTextAsync($"https://www.youtube.com/results?search_query={Uri.EscapeDataString(query)}", ct);
        return html is null ? [] : ParseYouTubeResults(html);
    }

    /// <summary>The results YouTube's search page embeds as <c>var ytInitialData = {…};</c>.</summary>
    internal static IReadOnlyList<VideoResult> ParseYouTubeResults(string html)
    {
        const string marker = "var ytInitialData = ";
        var start = html.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) return [];
        start += marker.Length;
        var end = html.IndexOf(";</script>", start, StringComparison.Ordinal);
        if (end < 0) return [];

        JsonDocument doc;
        try { doc = JsonDocument.Parse(html.AsMemory(start, end - start)); }
        catch (JsonException) { return []; }

        using (doc)
        {
            var results = new List<VideoResult>();
            Collect(doc.RootElement, results);
            return results.DistinctBy(r => r.Id).Take(12).ToList();
        }
    }

    private static void Collect(JsonElement e, List<VideoResult> results)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject())
                {
                    if (p.NameEquals("videoRenderer") && ToResult(p.Value) is { } result) results.Add(result);
                    else Collect(p.Value, results);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in e.EnumerateArray()) Collect(item, results);
                break;
        }
    }

    private static VideoResult? ToResult(JsonElement v)
    {
        if (Text(v, "videoId") is not { Length: 11 } id) return null;
        var title = Runs(v, "title");
        if (title.Length == 0) return null;
        var length = v.TryGetProperty("lengthText", out var l) ? Text(l, "simpleText") : null;
        return new VideoResult(id, title, Runs(v, "ownerText"), Seconds(length));
    }

    private static string Runs(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var p)) return "";
        if (Text(p, "simpleText") is { } simple) return simple;
        return p.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array
            ? string.Concat(runs.EnumerateArray().Select(r => Text(r, "text")))
            : "";
    }

    // "4:33", "1:02:10"
    private static double Seconds(string? text)
    {
        if (text is null) return 0;
        double total = 0;
        foreach (var part in text.Split(':'))
        {
            if (!int.TryParse(part, out var n)) return 0;
            total = total * 60 + n;
        }
        return total;
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        var text = await GetTextAsync(url, ct);
        if (text is null) return null;
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { return null; }
    }

    private async Task<string?> GetTextAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(ct) : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null; // timeout
        }
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? Meta(string html, string property)
    {
        var m = Regex.Match(html, $"<meta[^>]+property=\"{Regex.Escape(property)}\"[^>]+content=\"([^\"]*)\"");
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;
    }

    [GeneratedRegex("<title>(.+?) - (?:song|canción)[^<]*? (?:by|de|por) (.+?) \\| Spotify</title>")]
    private static partial Regex PageTitle();

    [GeneratedRegex("\"videoId\":\"([\\w-]{11})\"")]
    private static partial Regex VideoId();
}
