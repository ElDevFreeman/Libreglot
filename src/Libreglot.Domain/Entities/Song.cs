using Libreglot.Domain.Common;

namespace Libreglot.Domain.Entities;

/// <summary>
/// A song the learner added to their library: a YouTube video plus its time-synced lyrics (LRC format, from
/// LRCLIB). They listen line by line and write what they hear; the progress is kept so they can come back.
/// The lyrics stay on the device: only <see cref="LyricsId"/> is synced, and another device downloads them again.
/// </summary>
public sealed class Song : Entity
{
    public const double MaxOffsetSeconds = 600;

    private Song()
    {
    }

    public Song(string courseId, string videoId, string title, string artist, string lyrics, int lineCount,
        double durationSeconds, DateTime nowUtc, long lyricsId = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(lyrics);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineCount);

        CourseId = courseId;
        VideoId = videoId;
        Title = title.Trim();
        Artist = artist.Trim().TrimEnd('-', '–', '—').Trim();
        Lyrics = lyrics;
        LyricsId = lyricsId;
        LineCount = lineCount;
        DurationSeconds = durationSeconds;
        AddedAtUtc = Utc(nowUtc);
    }

    public string CourseId { get; private set; } = "";

    /// <summary>YouTube video id (the 11 characters after <c>watch?v=</c>).</summary>
    public string VideoId { get; private set; } = "";

    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";

    /// <summary>Lyrics in LRC format: <c>[mm:ss.xx] line</c>. Empty on a device that hasn't downloaded them yet.</summary>
    public string Lyrics { get; private set; } = "";

    /// <summary>Id of the lyrics on LRCLIB, to download them again; 0 when unknown (songs added before it was kept).</summary>
    public long LyricsId { get; private set; }

    /// <summary>Lines with words to write (instrumental breaks don't count).</summary>
    public int LineCount { get; private set; }

    public double DurationSeconds { get; private set; }

    /// <summary>Seconds added to the lyrics' times, for videos with an intro or a different cut.</summary>
    public double OffsetSeconds { get; private set; }

    /// <summary>Lines written in the current pass; practice resumes from here.</summary>
    public int LinesDone { get; private set; }

    /// <summary>
    /// Score (0-100) of each line in the current pass, comma-separated by line; empty where the line hasn't been answered.
    /// Answering a line again replaces its score.
    /// </summary>
    public string LineScores { get; private set; } = "";

    /// <summary>Best score of a whole pass (0-100): every line counts, the skipped ones as 0. Null until a pass is completed.</summary>
    public int? BestScore { get; private set; }

    public int TimesCompleted { get; private set; }
    public DateTime AddedAtUtc { get; private set; }
    public DateTime? LastPracticedAtUtc { get; private set; }

    public double Completion => LineCount == 0 ? 0 : (double)LinesDone / LineCount;

    /// <summary>Score of the current pass so far, over the lines answered (null before the first one).</summary>
    public int? PassScore
    {
        get
        {
            var answered = ParseScores().Where(s => s is not null).Select(s => s!.Value).ToList();
            return answered.Count == 0 ? null : (int)Math.Round(answered.Average());
        }
    }

    /// <summary>Rebuilds a song saved outside the database (the browser's storage).</summary>
    public static Song Restore(Guid id, string courseId, string videoId, string title, string artist, string lyrics, int lineCount,
        double durationSeconds, double offsetSeconds, int linesDone, int timesCompleted, DateTime addedAtUtc,
        DateTime? lastPracticedAtUtc, string? lineScores = null, int? bestScore = null, long lyricsId = 0) =>
        new()
        {
            Id = id, CourseId = courseId, VideoId = videoId, Title = title, Artist = artist, Lyrics = lyrics, LyricsId = lyricsId,
            LineCount = lineCount,
            DurationSeconds = durationSeconds, OffsetSeconds = offsetSeconds, LinesDone = linesDone, TimesCompleted = timesCompleted,
            AddedAtUtc = Utc(addedAtUtc), LastPracticedAtUtc = lastPracticedAtUtc is { } at ? Utc(at) : null,
            LineScores = lineScores ?? "", BestScore = bestScore is { } best ? Math.Clamp(best, 0, 100) : null
        };

    /// <summary>
    /// Lyrics downloaded again on this device. When they have another number of lines (LRCLIB edited them, or other
    /// lyrics of the same song were found), the current pass starts over so the scores keep matching the lines.
    /// </summary>
    /// <returns>Whether something that is synced changed (the id or the number of lines).</returns>
    public bool UseLyrics(long lyricsId, string lyrics, int lineCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lyrics);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineCount);
        var changed = lyricsId != LyricsId || lineCount != LineCount;
        Lyrics = lyrics;
        LyricsId = lyricsId;
        if (lineCount != LineCount)
        {
            LineCount = lineCount;
            Restart();
        }
        return changed;
    }

    public void SetOffset(double seconds) =>
        OffsetSeconds = Math.Round(Math.Clamp(seconds, -MaxOffsetSeconds, MaxOffsetSeconds), 2);

    public void ChangeVideo(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        VideoId = videoId;
        OffsetSeconds = 0;
    }

    /// <summary>Records how far the learner got; reaching the last line completes a pass, scores it and starts over.</summary>
    /// <returns>The score of the pass when this completed it; otherwise null.</returns>
    public int? Advance(int linesDone, DateTime nowUtc)
    {
        LastPracticedAtUtc = Utc(nowUtc);
        if (linesDone >= LineCount)
        {
            var score = (int)Math.Round(ParseScores().Sum(s => s ?? 0) / (double)LineCount);
            BestScore = Math.Max(BestScore ?? 0, score);
            TimesCompleted++;
            LinesDone = 0;
            LineScores = "";
            return score;
        }

        LinesDone = Math.Max(0, linesDone);
        return null;
    }

    /// <summary>Scores one line (0-based) of the current pass; answering it again replaces the score.</summary>
    public void ScoreLine(int index, int score)
    {
        if (index < 0 || index >= LineCount) return;
        var scores = ParseScores();
        scores[index] = Math.Clamp(score, 0, 100);
        LineScores = string.Join(',', scores.Select(s => s?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? ""));
    }

    public void Restart()
    {
        LinesDone = 0;
        LineScores = "";
    }

    private int?[] ParseScores()
    {
        var scores = new int?[LineCount];
        var parts = LineScores.Split(',');
        for (var i = 0; i < Math.Min(parts.Length, LineCount); i++)
            if (int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var s))
                scores[i] = Math.Clamp(s, 0, 100);
        return scores;
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
