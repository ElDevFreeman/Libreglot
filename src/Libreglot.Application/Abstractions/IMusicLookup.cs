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
/// The lyrics service couldn't be reached or didn't answer in time, so it is unknown whether the song has lyrics
/// (as opposed to an empty result: it has none).
/// </summary>
/// <param name="offline">True when the service (or the internet) can't be reached at all; false when it was slow or failing.</param>
public sealed class MusicUnavailableException(bool offline, Exception? inner = null)
    : Exception(offline ? "The lyrics service can't be reached." : "The lyrics service took too long or failed to answer.", inner)
{
    public bool Offline { get; } = offline;
}

/// <summary>
/// Looks songs up on free services that need no account or key: LRCLIB (open lyrics database) for the lyrics,
/// and the public oEmbed/search pages of YouTube and Spotify to turn a link into a song name and to find a video.
/// </summary>
public interface IMusicLookup
{
    /// <summary>Songs with synced lyrics matching a free-text query ("artist title").</summary>
    /// <exception cref="MusicUnavailableException">The lyrics service couldn't be reached or answered too late.</exception>
    Task<IReadOnlyList<LyricsMatch>> SearchLyricsAsync(string query, CancellationToken ct = default);

    /// <summary>The lyrics with this LRCLIB id, or null when they are gone or have no synced lyrics.</summary>
    /// <exception cref="MusicUnavailableException">The lyrics service couldn't be reached or answered too late.</exception>
    Task<LyricsMatch?> GetLyricsAsync(long id, CancellationToken ct = default);

    /// <summary>Title and channel of a YouTube video, or null when it doesn't exist or can't be embedded.</summary>
    Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default);

    /// <summary>
    /// Whether YouTube lets the video play outside youtube.com (oEmbed refuses the ones whose owner blocks it, the usual
    /// player errors 101/150). Null when it can't tell (YouTube couldn't be reached): the video may still play.
    /// A lookup that can't check it (the web's, through the API) doesn't, and no video is left out.
    /// </summary>
    Task<bool?> IsEmbeddableAsync(string videoId, CancellationToken ct = default) => Task.FromResult<bool?>(null);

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
