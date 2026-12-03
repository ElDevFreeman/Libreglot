using Libreglot.Domain.Common;

namespace Libreglot.Domain.Entities;

public enum ReviewKind
{
    Word = 1,
    Phrase = 2,
    Sentence = 3,
    Verb = 4
}

/// <summary>
/// Something the learner got wrong and should see again, scheduled with SM-2 (the algorithm behind Anki's
/// early versions): each correct review stretches the interval by the ease factor; a mistake starts over.
/// </summary>
public sealed class ReviewItem : Entity
{
    public const double InitialEase = 2.5;
    public const double MinimumEase = 1.3;

    /// <summary>From this interval on the item counts as learned (it still comes back now and then).</summary>
    public const int MasteredIntervalDays = 21;

    private ReviewItem()
    {
    }

    public ReviewItem(string courseId, ReviewKind kind, string key, DateTime nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        CourseId = courseId;
        Kind = kind;
        Key = key;
        Ease = InitialEase;
        DueAtUtc = Utc(nowUtc);
    }

    public string CourseId { get; private set; } = "";
    public ReviewKind Kind { get; private set; }

    /// <summary>Identifies the content: the word's term, the phrase or sentence text, or the verb's base form.</summary>
    public string Key { get; private set; } = "";

    public int Repetitions { get; private set; }
    public int IntervalDays { get; private set; }
    public double Ease { get; private set; }
    public int Lapses { get; private set; }
    public DateTime DueAtUtc { get; private set; }
    public DateTime? LastReviewedAtUtc { get; private set; }

    public bool IsMastered => IntervalDays >= MasteredIntervalDays;

    /// <summary>Rebuilds an item saved outside the database (the browser's storage).</summary>
    public static ReviewItem Restore(Guid id, string courseId, ReviewKind kind, string key, int repetitions, int intervalDays,
        double ease, int lapses, DateTime dueAtUtc, DateTime? lastReviewedAtUtc) =>
        new(courseId, kind, key, dueAtUtc)
        {
            Id = id, Repetitions = repetitions, IntervalDays = intervalDays, Ease = ease, Lapses = lapses,
            LastReviewedAtUtc = lastReviewedAtUtc is { } at ? Utc(at) : null
        };

    public bool IsDue(DateTime nowUtc) => DueAtUtc <= Utc(nowUtc);

    /// <summary>A mistake: back to the start, due right away, and a little harder from now on.</summary>
    public void Fail(DateTime nowUtc) => Grade(2, nowUtc);

    /// <summary>A correct answer. Only stretches the interval when the item was due; early practice changes nothing.</summary>
    public void Pass(DateTime nowUtc)
    {
        if (IsDue(nowUtc)) Grade(4, nowUtc);
    }

    /// <param name="quality">SM-2 quality, 0 (blackout) to 5 (perfect); below 3 is a lapse.</param>
    private void Grade(int quality, DateTime nowUtc)
    {
        var now = Utc(nowUtc);
        if (quality < 3)
        {
            if (Repetitions > 0 || IntervalDays > 0) Lapses++;
            Repetitions = 0;
            IntervalDays = 0;
        }
        else
        {
            Repetitions++;
            IntervalDays = Repetitions switch
            {
                1 => 1,
                2 => 6,
                _ => (int)Math.Round(IntervalDays * Ease)
            };
        }

        Ease = Math.Max(MinimumEase, Ease + 0.1 - (5 - quality) * (0.08 + (5 - quality) * 0.02));
        LastReviewedAtUtc = now;
        DueAtUtc = now.AddDays(IntervalDays);
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
