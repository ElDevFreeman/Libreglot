using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Dictation;
using Libreglot.Application.Review;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Songs;

/// <param name="Query">What was searched on LRCLIB (shown so the learner can refine it).</param>
/// <param name="VideoId">The video when the learner pasted a YouTube link; otherwise one is found when adding.</param>
public sealed record SongSearch(string Query, string? VideoId, IReadOnlyList<LyricsMatch> Matches, string? Problem = null);

/// <summary>
/// Songs to learn with: the learner pastes a YouTube or Spotify link (or a name), picks the lyrics, and then
/// listens line by line, writing what they hear.
/// </summary>
public sealed class SongService(
    ISongRepository songs,
    IMusicLookup lookup,
    CourseService courses,
    ReviewService review,
    IVocabularyRepository vocabulary,
    DictationChecker checker,
    IRandomizer random,
    TimeProvider time)
{
    /// <summary>A written line counts as right from this score on (like the dictation).</summary>
    public const int PassingScore = 80;

    public async Task<IReadOnlyList<Song>> GetLibraryAsync(CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        return (await songs.GetByCourseAsync(course.Id, ct))
            .OrderByDescending(s => s.LastPracticedAtUtc ?? s.AddedAtUtc)
            .ToList();
    }

    public Task<Song?> GetAsync(Guid id, CancellationToken ct = default) => songs.GetAsync(id, ct);

    public async Task<SongSearch> SearchAsync(string input, CancellationToken ct = default)
    {
        var link = SongLinks.Parse(input);
        string? videoId = null;
        string query;
        switch (link.Kind)
        {
            case SongLinkKind.YouTube:
                var video = await lookup.GetYouTubeVideoAsync(link.Value, ct);
                if (video is null) return new SongSearch("", null, [], "No encontramos ese video de YouTube, o no se puede insertar en otras páginas.");
                videoId = link.Value;
                query = QueryFor(video);
                break;
            case SongLinkKind.Spotify:
                var track = await lookup.GetSpotifyTrackAsync(link.Value, ct);
                if (track is null) return new SongSearch("", null, [], "No pudimos leer esa canción de Spotify. Prueba escribiendo su nombre.");
                query = SongLinks.CleanTitle(track);
                break;
            default:
                query = link.Value;
                break;
        }

        if (query.Length == 0) return new SongSearch("", videoId, []);
        var matches = await lookup.SearchLyricsAsync(query, ct);
        return new SongSearch(query, videoId, matches);
    }

    /// <summary>Saves the chosen lyrics; without a video, the first YouTube result for the song is used.</summary>
    /// <returns>The new song, or null when no video could be found.</returns>
    public async Task<Song?> AddAsync(LyricsMatch match, string? videoId, CancellationToken ct = default)
    {
        var lines = LrcParser.Parse(match.SyncedLyrics);
        if (lines.Count == 0) return null;

        var title = WithoutArtist(match.Title, match.Artist);
        videoId ??= (await lookup.FindYouTubeVideosAsync($"{match.Artist} {title}", ct)).FirstOrDefault();
        if (videoId is null) return null;

        var course = await courses.GetCurrentAsync(ct);
        var song = new Song(course.Id, videoId, title, match.Artist, match.SyncedLyrics, lines.Count,
            match.DurationSeconds, time.GetUtcNow().UtcDateTime);
        await songs.SaveAsync(song, ct);
        return song;
    }

    /// <summary>Uses another video (a different version, or one that plays in the app).</summary>
    public async Task<bool> ChangeVideoAsync(Song song, string link, CancellationToken ct = default)
    {
        var parsed = SongLinks.Parse(link);
        if (parsed.Kind != SongLinkKind.YouTube || await lookup.GetYouTubeVideoAsync(parsed.Value, ct) is null) return false;
        song.ChangeVideo(parsed.Value);
        await songs.SaveAsync(song, ct);
        return true;
    }

    /// <summary>
    /// Other uploads of the same song, for when the video can't be played outside YouTube (labels often block
    /// the official video). Lyric and audio uploads come first: they rarely block it and follow the record's timing.
    /// </summary>
    public async Task<IReadOnlyList<string>> FindOtherVideosAsync(Song song, CancellationToken ct = default)
    {
        var name = $"{song.Artist} {WithoutArtist(song.Title, song.Artist)}";
        var found = new List<string>();
        foreach (var query in new[] { name + " lyrics", name + " audio", name })
            found.AddRange(await lookup.FindYouTubeVideosAsync(query, ct));
        return found.Where(id => id != song.VideoId).Distinct().ToList();
    }

    public async Task UseVideoAsync(Song song, string videoId, CancellationToken ct = default)
    {
        song.ChangeVideo(videoId);
        await songs.SaveAsync(song, ct);
    }

    public Task SaveAsync(Song song, CancellationToken ct = default) => songs.SaveAsync(song, ct);

    public Task DeleteAsync(Song song, CancellationToken ct = default) => songs.DeleteAsync(song.Id, ct);

    public static IReadOnlyList<LyricLine> Lines(Song song) => LrcParser.Parse(song.Lyrics);

    public SongExercise CreateExercise(Song song, IReadOnlyList<LyricLine> lines, int index, SongMode mode) =>
        SongExercises.Create(lines[index], lines, mode, SongExercises.Difficulty(song.TimesCompleted), random);

    /// <summary>Checks a whole written line, word by word like the dictation.</summary>
    public DictationResult CheckLine(SongExercise exercise, string typed) => checker.Check(exercise.Line.Text, typed);

    /// <summary>
    /// Saves how far the learner got. Missed words that are part of the course vocabulary go to the review queue.
    /// </summary>
    public async Task RecordLineAsync(Song song, int linesDone, IEnumerable<string> missedWords, CancellationToken ct = default)
    {
        song.Advance(linesDone, time.GetUtcNow().UtcDateTime);
        await songs.SaveAsync(song, ct);

        var missed = missedWords.ToList();
        if (missed.Count == 0) return;
        var known = await vocabulary.GetAllAsync(song.CourseId, ct);
        foreach (var word in known.Where(w => missed.Any(m => Words.WordPracticeService.Matches(w.Term, m))).DistinctBy(w => w.Term))
            await review.RecordAsync(word, false, ct);
    }

    // LRCLIB titles sometimes repeat the artist: "Sting - Shape of My Heart" by "Sting".
    private static string WithoutArtist(string title, string artist)
    {
        foreach (var separator in new[] { " - ", " – ", " — " })
            if (artist.Length > 0 && title.StartsWith(artist + separator, StringComparison.OrdinalIgnoreCase))
                return title[(artist.Length + separator.Length)..].Trim();
        return title;
    }

    // "Let It Be (Remastered 2009)" by "The Beatles - Topic" → "The Beatles Let It Be".
    private static string QueryFor(VideoInfo video)
    {
        var title = SongLinks.CleanTitle(video.Title);
        if (video.Title.Contains(" - ") || video.Title.Contains(" – ")) return title;
        var channel = video.Author.Replace(" - Topic", "").Replace("VEVO", "").Replace("Official", "").Trim();
        return SongLinks.CleanTitle($"{channel} {title}");
    }
}
