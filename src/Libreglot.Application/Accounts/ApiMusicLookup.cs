using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Accounts;

/// <summary>
/// The music lookups through the API's <c>/music</c> proxy: the browser can't call LRCLIB, YouTube or Spotify itself
/// (CORS). Like the direct lookup, a service that can't be reached just finds nothing.
/// </summary>
public sealed class ApiMusicLookup(HttpClient http) : IMusicLookup
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<LyricsMatch>> SearchLyricsAsync(string query, CancellationToken ct = default) =>
        await GetLyricsAsync<List<LyricsMatch>>("music/lyrics?q=" + Uri.EscapeDataString(query), ct) ?? [];

    public Task<LyricsMatch?> GetLyricsAsync(long id, CancellationToken ct = default) =>
        id <= 0 ? Task.FromResult<LyricsMatch?>(null) : GetLyricsAsync<LyricsMatch>($"music/lyrics/{id}", ct);

    private async Task<T?> GetLyricsAsync<T>(string path, CancellationToken ct) where T : class
    {
        if (http.BaseAddress is null) throw new MusicUnavailableException(offline: true);
        try
        {
            using var response = await http.GetAsync(path, ct);
            if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new MusicUnavailableException(offline: false);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (HttpRequestException e)
        {
            throw new MusicUnavailableException(offline: true, e);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MusicUnavailableException(offline: false, e); // timeout
        }
    }

    public Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default) =>
        GetAsync<VideoInfo>("music/youtube/" + Uri.EscapeDataString(videoId), ct);

    public Task<string?> GetSpotifyTrackAsync(string trackId, CancellationToken ct = default) =>
        GetAsync<string>("music/spotify/" + Uri.EscapeDataString(trackId), ct);

    public async Task<IReadOnlyList<string>> FindYouTubeVideosAsync(string query, CancellationToken ct = default) =>
        await GetAsync<List<string>>("music/youtube?q=" + Uri.EscapeDataString(query), ct) ?? [];

    public async Task<IReadOnlyList<VideoResult>> SearchYouTubeAsync(string query, CancellationToken ct = default) =>
        await GetAsync<List<VideoResult>>("music/videos?q=" + Uri.EscapeDataString(query), ct) ?? [];

    public async Task<IReadOnlyList<CaptionWord>> GetCaptionsAsync(string videoId, string language, CancellationToken ct = default) =>
        await GetAsync<List<CaptionWord>>($"music/captions/{Uri.EscapeDataString(videoId)}?lang={Uri.EscapeDataString(language)}", ct) ?? [];

    private async Task<T?> GetAsync<T>(string path, CancellationToken ct)
    {
        if (http.BaseAddress is null) return default;
        try
        {
            using var response = await http.GetAsync(path, ct);
            if (response.StatusCode == HttpStatusCode.NotFound || !response.IsSuccessStatusCode) return default;
            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (HttpRequestException)
        {
            return default;
        }
        catch (JsonException)
        {
            return default;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return default; // timeout
        }
    }
}
