using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Dictation;
using Libreglot.Application.Review;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Songs;

/// <param name="Query">What was searched on LRCLIB (shown so the learner can refine it).</param>
/// <param name="VideoId">The video when the learner pasted a YouTube link or chose one; otherwise one is found when adding.</param>
/// <param name="Videos">YouTube results when the learner searched by name, to choose the version to listen to.</param>
public sealed record SongSearch(string Query, string? VideoId, IReadOnlyList<LyricsMatch> Matches, string? Problem = null,
    IReadOnlyList<VideoResult>? Videos = null)
{
    public IReadOnlyList<VideoResult> Videos { get; init; } = Videos ?? [];

    /// <summary>The chosen video, among the results.</summary>
    public VideoResult? Video => Videos.FirstOrDefault(v => v.Id == VideoId);
}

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
                if (query.Length == 0) return new SongSearch("", null, []);
                // By name: the lyrics and the videos are looked up at once; the learner picks the video.
                var lyrics = lookup.SearchLyricsAsync(query, ct);
                var videos = lookup.SearchYouTubeAsync(query, ct);
                var found = await lyrics;
                var ordered = TimedFirst(await videos, found);
                // A video of the same song and as long as some lyrics follows their timing: it is chosen already
                // (the learner can change it), unless its owner blocks it outside YouTube and another one doesn't.
                var fitting = ordered.Where(v => found.Any(m => SongMatch.Fits(v, m))).ToList();
                var best = (await PlayableFirstAsync(fitting, ct)).FirstOrDefault() ?? fitting.FirstOrDefault();
                return new SongSearch(query, best?.Id, found, Videos: ordered);
        }

        if (query.Length == 0) return new SongSearch("", videoId, []);
        var matches = await lookup.SearchLyricsAsync(query, ct);
        return new SongSearch(query, videoId, matches);
    }

    /// <summary>
    /// The learner picked one of the videos found by name. The lyrics are always re-searched using the chosen video's
    /// title so the results match the selected song. When that finds nothing (a fan upload: "Yellow (Lyrics)" by
    /// "Dan"), the lyrics found by name stay.
    /// </summary>
    public async Task<SongSearch> ChooseVideoAsync(SongSearch search, VideoResult video, CancellationToken ct = default)
    {
        var query = QueryFor(new VideoInfo(video.Title, video.Channel));
        var matches = query.Length == 0 ? [] : await lookup.SearchLyricsAsync(query, ct);
        if (matches.Count == 0 && search.Matches.Count > 0)
            return search with { VideoId = video.Id, Problem = null };
        return search with { Query = query, VideoId = video.Id, Matches = matches, Problem = null };
    }

    /// <summary>
    /// Lyrics of the song the chosen video plays come first, the closest in length first: they are most likely the
    /// same recording. Another song that just lasts about the same doesn't.
    /// </summary>
    public static IReadOnlyList<LyricsMatch> Ranked(SongSearch search)
    {
        if (search.Video is not { } video) return search.Matches;
        double Gap(LyricsMatch m) => video.DurationSeconds > 0 ? Math.Abs(m.DurationSeconds - video.DurationSeconds) : double.MaxValue;
        bool Fits(LyricsMatch m) => SongMatch.Fits(video, m);
        // The rest keep LRCLIB's order, which is by relevance.
        return search.Matches
            .OrderBy(m => Fits(m) ? 0 : SongMatch.SameSong(video, m) ? 1 : 2)
            .ThenBy(m => Fits(m) ? Gap(m) : 0)
            .ToList();
    }

    /// <summary>A video and lyrics this close in length are the same recording, so the lyrics' times fit the video.</summary>
    public const double SameLengthSeconds = 5;

    public static bool SameLength(VideoResult video, double lyricsSeconds) =>
        video.DurationSeconds > 0 && lyricsSeconds > 0 && Math.Abs(video.DurationSeconds - lyricsSeconds) <= SameLengthSeconds;

    /// <summary>
    /// Videos as long as some of the lyrics first (the closest first: no intro or outro to throw the timing off),
    /// then those with fewer ads; otherwise YouTube's order stays.
    /// </summary>
    public static IReadOnlyList<VideoResult> TimedFirst(IEnumerable<VideoResult> videos, IEnumerable<double> lyricsSeconds)
    {
        var lengths = lyricsSeconds.ToList();
        double Gap(VideoResult v) => lengths.Count == 0 || v.DurationSeconds <= 0
            ? double.MaxValue
            : lengths.Min(l => Math.Abs(v.DurationSeconds - l));
        return videos
            .OrderBy(v => Gap(v) <= SameLengthSeconds ? 0 : 1)
            .ThenBy(v => VideoAds.FewerAds(v) ? 0 : 1)
            .ThenBy(v => Gap(v) <= SameLengthSeconds ? Gap(v) : 0)
            .ToList();
    }

    /// <summary>Like the other, but a video only counts as long as the lyrics of its own song (see <see cref="SongMatch"/>).</summary>
    public static IReadOnlyList<VideoResult> TimedFirst(IEnumerable<VideoResult> videos, IReadOnlyList<LyricsMatch> lyrics)
    {
        var list = videos.ToList();
        return list
            .OrderBy(v => lyrics.Any(m => SongMatch.Fits(v, m)) ? 0 : 1)
            .ThenBy(v => VideoAds.FewerAds(v) ? 0 : 1)
            .ThenBy(v => lyrics.Where(m => SongMatch.Fits(v, m)).Select(m => Math.Abs(v.DurationSeconds - m.DurationSeconds))
                .DefaultIfEmpty(0).Min())
            .ToList();
    }

    /// <summary>Saves the chosen lyrics; without a video, the first YouTube result for the song is used.</summary>
    /// <returns>The new song, or null when no video could be found.</returns>
    public async Task<Song?> AddAsync(LyricsMatch match, string? videoId, CancellationToken ct = default)
    {
        var lines = LrcParser.Parse(match.SyncedLyrics);
        if (lines.Count == 0) return null;

        var title = WithoutArtist(match.Title, match.Artist);
        videoId ??= await FindVideoAsync($"{match.Artist} {title}", match, ct);
        if (videoId is null) return null;

        var course = await courses.GetCurrentAsync(ct);
        var song = new Song(course.Id, videoId, title, match.Artist, match.SyncedLyrics, lines.Count,
            match.DurationSeconds, time.GetUtcNow().UtcDateTime, match.Id);
        await AlignAsync(song, lines, ct);
        await songs.SaveAsync(song, ct);
        return song;
    }

    /// <summary>
    /// The lyrics stay on the device that added the song; another one gets the song without them (see
    /// <see cref="Song.LyricsId"/>) and downloads them here, by id, or by title and artist when LRCLIB no longer
    /// has them (or the song was added before the id was kept).
    /// </summary>
    /// <returns>Whether the song has its lyrics now. False when LRCLIB doesn't have them any more.</returns>
    /// <exception cref="MusicUnavailableException">LRCLIB couldn't be reached.</exception>
    public async Task<bool> EnsureLyricsAsync(Song song, CancellationToken ct = default)
    {
        if (Lines(song).Count > 0) return true;

        var match = await lookup.GetLyricsAsync(song.LyricsId, ct);
        if (match is null || LrcParser.Parse(match.SyncedLyrics).Count == 0)
        {
            var found = await lookup.SearchLyricsAsync($"{song.Artist} {WithoutArtist(song.Title, song.Artist)}", ct);
            // The same lines first, so the progress still fits; then the closest in length (the same recording).
            match = found
                .Where(m => LrcParser.Parse(m.SyncedLyrics).Count > 0)
                .OrderBy(m => LrcParser.Parse(m.SyncedLyrics).Count == song.LineCount ? 0 : 1)
                .ThenBy(m => Math.Abs(m.DurationSeconds - song.DurationSeconds))
                .FirstOrDefault();
        }
        if (match is null) return false;

        song.UseLyrics(match.Id, match.SyncedLyrics, LrcParser.Parse(match.SyncedLyrics).Count);
        await songs.SaveAsync(song, ct);
        return true;
    }

    /// <summary>
    /// Shifts the lyrics to the video using its YouTube captions (an intro, a longer version). False when the captions
    /// are missing or don't tell; the offset then stays as it was.
    /// </summary>
    public async Task<bool> SyncWithCaptionsAsync(Song song, CancellationToken ct = default)
    {
        if (!await AlignAsync(song, Lines(song), ct)) return false;
        await songs.SaveAsync(song, ct);
        return true;
    }

    private async Task<bool> AlignAsync(Song song, IReadOnlyList<LyricLine> lines, CancellationToken ct)
    {
        var language = song.CourseId.Split('-')[0];
        var captions = await lookup.GetCaptionsAsync(song.VideoId, language, ct);
        if (SongSync.Offset(lines, captions) is not { } offset) return false;
        song.SetOffset(offset);
        return true;
    }

    /// <summary>Uses another video (a different version, or one that plays in the app).</summary>
    public async Task<bool> ChangeVideoAsync(Song song, string link, CancellationToken ct = default)
    {
        var parsed = SongLinks.Parse(link);
        if (parsed.Kind != SongLinkKind.YouTube || await lookup.GetYouTubeVideoAsync(parsed.Value, ct) is null) return false;
        song.ChangeVideo(parsed.Value);
        await AlignAsync(song, Lines(song), ct);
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
        var found = new List<VideoResult>();
        foreach (var query in new[] { name + " lyrics", name + " audio", name })
            found.AddRange(await lookup.SearchYouTubeAsync(query, ct));
        // Those as long as the lyrics first, so the next one tried keeps the timing.
        var others = TimedFirst(found.DistinctBy(v => v.Id), [song.DurationSeconds]).Where(v => v.Id != song.VideoId).ToList();
        return (await PlayableFirstAsync(others, ct)).Select(v => v.Id).ToList();
    }

    /// <summary>How many videos are checked with <see cref="IMusicLookup.IsEmbeddableAsync"/> at most, one request each.</summary>
    public const int MaxEmbedChecks = 5;

    /// <summary>
    /// The videos without the first ones whose owner blocks them outside YouTube (they would fail in the app with
    /// errors 101/150). Checks in order and stops at the first that may play, after <see cref="MaxEmbedChecks"/>, or
    /// when YouTube can't tell (then nothing more is left out).
    /// </summary>
    private async Task<List<VideoResult>> PlayableFirstAsync(IReadOnlyList<VideoResult> videos, CancellationToken ct)
    {
        var blocked = 0;
        while (blocked < Math.Min(videos.Count, MaxEmbedChecks) && await lookup.IsEmbeddableAsync(videos[blocked].Id, ct) == false)
            blocked++;
        return videos.Skip(blocked).ToList();
    }

    /// <summary>
    /// The video for the lyrics: one as long as them (same recording) when there is one, else the first; one that can
    /// be played outside YouTube first. When none of those checked can, the best one stays (the page tries others).
    /// </summary>
    private async Task<string?> FindVideoAsync(string query, LyricsMatch match, CancellationToken ct)
    {
        var videos = await lookup.SearchYouTubeAsync(query, ct);
        if (videos.Count > 0)
        {
            var ordered = TimedFirst(videos, [match]);
            return ((await PlayableFirstAsync(ordered, ct)).FirstOrDefault() ?? ordered[0]).Id;
        }
        var ids = await lookup.FindYouTubeVideosAsync(query, ct);
        if (ids.Count == 0) return null;
        var playable = await PlayableFirstAsync(ids.Select(id => new VideoResult(id, "", "", 0)).ToList(), ct);
        return playable.FirstOrDefault()?.Id ?? ids[0];
    }

    public async Task UseVideoAsync(Song song, string videoId, CancellationToken ct = default)
    {
        song.ChangeVideo(videoId);
        await AlignAsync(song, Lines(song), ct);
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
    /// Saves how far the learner got and, when given, the score (0-100) of the line just answered (the one before
    /// <paramref name="linesDone"/>). Missed words that are part of the course vocabulary go to the review queue.
    /// </summary>
    /// <returns>The score of the whole pass when this line completed it; otherwise null.</returns>
    public async Task<int?> RecordLineAsync(Song song, int linesDone, IEnumerable<string> missedWords, int? score = null,
        CancellationToken ct = default)
    {
        if (score is { } s) song.ScoreLine(linesDone - 1, s);
        var pass = song.Advance(linesDone, time.GetUtcNow().UtcDateTime);
        await songs.SaveAsync(song, ct);

        var missed = missedWords.ToList();
        if (missed.Count == 0) return pass;
        var known = await vocabulary.GetAllAsync(song.CourseId, ct);
        foreach (var word in known.Where(w => missed.Any(m => Words.WordPracticeService.Matches(w.Term, m))).DistinctBy(w => w.Term))
            await review.RecordAsync(word, false, ct);
        return pass;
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
