using Libreglot.Domain.Common;

namespace Libreglot.Domain.Entities;

/// <summary>
/// A song the learner added to their library: a YouTube video plus its time-synced lyrics (LRC format, from
/// LRCLIB). They listen line by line and write what they hear; the progress is kept so they can come back.
/// </summary>
public sealed class Song : Entity
{
    public const double MaxOffsetSeconds = 600;

    private Song()
    {
    }

    public Song(string courseId, string videoId, string title, string artist, string lyrics, int lineCount,
        double durationSeconds, DateTime nowUtc)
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
        LineCount = lineCount;
        DurationSeconds = durationSeconds;
        AddedAtUtc = Utc(nowUtc);
    }

    public string CourseId { get; private set; } = "";

    /// <summary>YouTube video id (the 11 characters after <c>watch?v=</c>).</summary>
    public string VideoId { get; private set; } = "";

    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";

    /// <summary>Lyrics in LRC format: <c>[mm:ss.xx] line</c>.</summary>
    public string Lyrics { get; private set; } = "";

    /// <summary>Lines with words to write (instrumental breaks don't count).</summary>
    public int LineCount { get; private set; }

    public double DurationSeconds { get; private set; }

    /// <summary>Seconds added to the lyrics' times, for videos with an intro or a different cut.</summary>
    public double OffsetSeconds { get; private set; }

    /// <summary>Lines written in the current pass; practice resumes from here.</summary>
    public int LinesDone { get; private set; }

    public int TimesCompleted { get; private set; }
    public DateTime AddedAtUtc { get; private set; }
    public DateTime? LastPracticedAtUtc { get; private set; }

    public double Completion => LineCount == 0 ? 0 : (double)LinesDone / LineCount;

    /// <summary>Rebuilds a song saved outside the database (the browser's storage).</summary>
    public static Song Restore(Guid id, string courseId, string videoId, string title, string artist, string lyrics, int lineCount,
        double durationSeconds, double offsetSeconds, int linesDone, int timesCompleted, DateTime addedAtUtc,
        DateTime? lastPracticedAtUtc) =>
        new()
        {
            Id = id, CourseId = courseId, VideoId = videoId, Title = title, Artist = artist, Lyrics = lyrics, LineCount = lineCount,
            DurationSeconds = durationSeconds, OffsetSeconds = offsetSeconds, LinesDone = linesDone, TimesCompleted = timesCompleted,
            AddedAtUtc = Utc(addedAtUtc), LastPracticedAtUtc = lastPracticedAtUtc is { } at ? Utc(at) : null
        };

    public void SetOffset(double seconds) =>
        OffsetSeconds = Math.Round(Math.Clamp(seconds, -MaxOffsetSeconds, MaxOffsetSeconds), 2);

    public void ChangeVideo(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        VideoId = videoId;
        OffsetSeconds = 0;
    }

    /// <summary>Records how far the learner got; reaching the last line completes a pass and starts over.</summary>
    public void Advance(int linesDone, DateTime nowUtc)
    {
        LastPracticedAtUtc = Utc(nowUtc);
        if (linesDone >= LineCount)
        {
            TimesCompleted++;
            LinesDone = 0;
        }
        else
        {
            LinesDone = Math.Max(0, linesDone);
        }
    }

    public void Restart() => LinesDone = 0;

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
