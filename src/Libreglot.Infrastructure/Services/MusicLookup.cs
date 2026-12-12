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
        string text;
        try
        {
            text = await GetLyricsTextAsync(url, ct);
        }
        catch (MusicUnavailableException e) when (!e.Offline)
        {
            // LRCLIB is sometimes slow for a moment; a second try usually answers.
            text = await GetLyricsTextAsync(url, ct);
        }
        using var doc = Parse(text);
        if (doc?.RootElement.ValueKind != JsonValueKind.Array) return [];

        var matches = new List<LyricsMatch>();
        foreach (var e in doc.RootElement.EnumerateArray())
            if (ToMatch(e) is { } match) matches.Add(match);
        // The same recording is often uploaded several times; keep one per title, artist and length.
        return matches.DistinctBy(m => (m.Title.ToLowerInvariant(), m.Artist.ToLowerInvariant(), Math.Round(m.DurationSeconds))).Take(8).ToList();
    }

    public async Task<LyricsMatch?> GetLyricsAsync(long id, CancellationToken ct = default)
    {
        if (id <= 0) return null;
        var url = $"https://lrclib.net/api/get/{id}";
        string text;
        try
        {
            text = await GetLyricsTextAsync(url, ct);
        }
        catch (MusicUnavailableException e) when (!e.Offline)
        {
            text = await GetLyricsTextAsync(url, ct);
        }
        using var doc = Parse(text);
        return doc?.RootElement.ValueKind == JsonValueKind.Object ? ToMatch(doc.RootElement) : null;
    }

    private static LyricsMatch? ToMatch(JsonElement e) =>
        Text(e, "syncedLyrics") is { Length: > 0 } synced
            ? new LyricsMatch(
                e.TryGetProperty("id", out var id) && id.TryGetInt64(out var n) ? n : 0,
                Text(e, "trackName") ?? "", Text(e, "artistName") ?? "", Text(e, "albumName") ?? "",
                e.TryGetProperty("duration", out var d) && d.TryGetDouble(out var s) ? s : 0,
                synced)
            : null;

    private static string OEmbed(string videoId) =>
        $"https://www.youtube.com/oembed?format=json&url={Uri.EscapeDataString("https://www.youtube.com/watch?v=" + videoId)}";

    public async Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default)
    {
        using var doc = await GetJsonAsync(OEmbed(videoId), ct);
        return doc is null ? null : new VideoInfo(Text(doc.RootElement, "title") ?? "", Text(doc.RootElement, "author_name") ?? "");
    }

    public async Task<bool?> IsEmbeddableAsync(string videoId, CancellationToken ct = default)
    {
        try
        {
            using var request = YouTubeRequest(OEmbed(videoId));
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) return true;
            // 401/403: the owner blocks embedding; 404: gone or private.
            return response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound ? false : null;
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

    // The caption links of the watch page need a token now; the ones YouTube's Android app gets don't.
    private const string PlayerRequest =
        """{"context":{"client":{"clientName":"ANDROID","clientVersion":"20.10.38","androidSdkVersion":30,"hl":"en"}},"videoId":"{id}"}""";

    public async Task<IReadOnlyList<CaptionWord>> GetCaptionsAsync(string videoId, string language, CancellationToken ct = default)
    {
        string? track;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/player?prettyPrint=false")
            {
                Content = new StringContent(PlayerRequest.Replace("{id}", videoId), System.Text.Encoding.UTF8, "application/json")
            };
            request.Headers.UserAgent.ParseAdd("com.google.android.youtube/20.10.38 (Linux; U; Android 11) gzip");
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return [];
            using var player = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            track = CaptionTrack(player.RootElement, language);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return [];
        }
        if (track is null) return [];
        var xml = await GetTextAsync(track + "&fmt=3", ct);
        return xml is null ? [] : ParseCaptions(xml);
    }

    /// <summary>The link of the captions in the language: written ones first, then auto-generated ("asr").</summary>
    internal static string? CaptionTrack(JsonElement player, string language)
    {
        if (!player.TryGetProperty("captions", out var c)
            || !c.TryGetProperty("playerCaptionsTracklistRenderer", out var r)
            || !r.TryGetProperty("captionTracks", out var tracks)
            || tracks.ValueKind != JsonValueKind.Array) return null;
        return tracks.EnumerateArray()
            .Where(t => Text(t, "languageCode") is { } code
                        && (code == language || code.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(t => Text(t, "kind") == "asr" ? 1 : 0)
            .Select(t => Text(t, "baseUrl"))
            .FirstOrDefault(u => u is not null);
    }

    /// <summary>
    /// Words of YouTube's timedtext format 3: <c>&lt;p t="ms"&gt;</c> paragraphs, with <c>&lt;s t="ms from p"&gt;</c>
    /// words in auto-generated ones. Sound labels ("[Music]") are left out.
    /// </summary>
    internal static IReadOnlyList<CaptionWord> ParseCaptions(string xml)
    {
        var words = new List<CaptionWord>();
        try
        {
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            foreach (var p in doc.Descendants("p"))
            {
                if (!double.TryParse((string?)p.Attribute("t"), out var pt)) continue;
                var parts = p.Elements("s").ToList();
                if (parts.Count == 0)
                {
                    var t = pt / 1000;
                    foreach (var w in p.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) words.Add(new CaptionWord(t, w));
                    continue;
                }
                foreach (var s in parts)
                {
                    var t = (pt + (double.TryParse((string?)s.Attribute("t"), out var st) ? st : 0)) / 1000;
                    foreach (var w in s.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) words.Add(new CaptionWord(t, w));
                }
            }
        }
        catch (System.Xml.XmlException)
        {
            return [];
        }
        return words.Where(w => !w.Text.Contains('[') && !w.Text.Contains(']')).ToList();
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
        return text is null ? null : Parse(text);
    }

    private static JsonDocument? Parse(string text)
    {
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>Like <see cref="GetTextAsync"/>, but tells a failure apart from an answer.</summary>
    private async Task<string> GetLyricsTextAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new MusicUnavailableException(offline: false);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(ct) : "[]";
        }
        catch (HttpRequestException e)
        {
            throw new MusicUnavailableException(offline: true, e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MusicUnavailableException(offline: false, e); // timeout
        }
    }

    // Saying no to YouTube's cookie consent page (shown to European visitors instead of the results), like music.js.
    private const string YouTubeConsent = "SOCS=CAI; CONSENT=PENDING+987";

    /// <summary>A GET that carries the consent cookie when it goes to youtube.com, and only then.</summary>
    private static HttpRequestMessage YouTubeRequest(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        var host = request.RequestUri!.Host;
        if (host == "youtube.com" || host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase))
            request.Headers.TryAddWithoutValidation("Cookie", YouTubeConsent);
        return request;
    }

    private async Task<string?> GetTextAsync(string url, CancellationToken ct)
    {
        try
        {
            using var request = YouTubeRequest(url);
            using var response = await http.SendAsync(request, ct);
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
