namespace Libreglot.Application.Abstractions;

/// <summary>Time-synced lyrics found for a song.</summary>
/// <param name="SyncedLyrics">LRC text (<c>[mm:ss.xx] line</c>).</param>
public sealed record LyricsMatch(long Id, string Title, string Artist, string Album, double DurationSeconds, string SyncedLyrics);

/// <param name="Author">Channel name ("The Beatles - Topic", "QueenVEVO").</param>
public sealed record VideoInfo(string Title, string Author);

/// <summary>A video found on YouTube.</summary>
/// <param name="DurationSeconds">0 when YouTube didn't say (e.g. a live stream).</param>
public sealed record VideoResult(string Id, string Title, string Channel, double DurationSeconds);

/// <summary>A word of a video's captions and when it is said, in seconds.</summary>
public sealed record CaptionWord(double Start, string Text);

/// <summary>
/// Looks songs up on free services that need no account or key: LRCLIB (open lyrics database) for the lyrics,
/// and the public oEmbed/search pages of YouTube and Spotify to turn a link into a song name and to find a video.
/// </summary>
public interface IMusicLookup
{
    /// <summary>Songs with synced lyrics matching a free-text query ("artist title").</summary>
    Task<IReadOnlyList<LyricsMatch>> SearchLyricsAsync(string query, CancellationToken ct = default);

    /// <summary>Title and channel of a YouTube video, or null when it doesn't exist or can't be embedded.</summary>
    Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default);

    /// <summary>"Title Artist" of a Spotify track, or null.</summary>
    Task<string?> GetSpotifyTrackAsync(string trackId, CancellationToken ct = default);

    /// <summary>Ids of the YouTube videos for the query, best match first.</summary>
    Task<IReadOnlyList<string>> FindYouTubeVideosAsync(string query, CancellationToken ct = default);

    /// <summary>YouTube videos for the query with their title, channel and length, best match first.</summary>
    Task<IReadOnlyList<VideoResult>> SearchYouTubeAsync(string query, CancellationToken ct = default);

    /// <summary>
    /// The words of a video's captions in the language (written ones preferred over auto-generated), or none when it
    /// has none or YouTube doesn't give them. Used only to line the lyrics up with the video.
    /// </summary>
    Task<IReadOnlyList<CaptionWord>> GetCaptionsAsync(string videoId, string language, CancellationToken ct = default);
}
