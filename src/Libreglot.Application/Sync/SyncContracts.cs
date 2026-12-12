using Libreglot.Domain.Entities;
using System.Text.Json.Serialization;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Sync;

// Wire format of POST /sync, shared by the API and the apps. A device keeps its own copy of the learner's progress
// and exchanges changes with the server:
//  - practice sessions are append-only, deduplicated by id;
//  - review items (matched by course, kind and key, since two offline devices may create the same one), songs and
//    preferences are last-write-wins by UpdatedAtUtc. Deleted songs travel as tombstones.
// Property names match the entities', so the stores can copy values across by name.

/// <param name="Since">Cursor returned by the previous sync; null on the first one (everything is returned).</param>
/// <param name="Changes">What changed on the device since its last successful push.</param>
/// <param name="Version">What the device understands; older apps don't send it (0).</param>
public sealed record SyncRequest(DateTime? Since, SyncChanges Changes, int Version = 0)
{
    /// <summary>
    /// 1: songs travel without their lyrics (only the LRCLIB id). Older apps expect the lyrics in every song, so
    /// they get no songs from the server.
    /// </summary>
    public const int LyricsOnDevices = 1;

    public const int CurrentVersion = LyricsOnDevices;
}

/// <param name="Cursor">Send it back as <see cref="SyncRequest.Since"/> next time.</param>
/// <param name="Changes">What changed on the server since <see cref="SyncRequest.Since"/> (may echo the device's own).</param>
public sealed record SyncResponse(DateTime Cursor, SyncChanges Changes);

public sealed record SyncChanges(
    IReadOnlyList<SessionChange> Sessions,
    IReadOnlyList<ReviewChange> Reviews,
    IReadOnlyList<SongChange> Songs,
    IReadOnlyList<PreferenceChange> Preferences)
{
    /// <summary>Most rows of each kind in one request; devices send the rest in the next one.</summary>
    public const int MaxPerKind = 500;

    public static SyncChanges Empty { get; } = new([], [], [], []);

    [JsonIgnore]
    public int Count => Sessions.Count + Reviews.Count + Songs.Count + Preferences.Count;
}

public sealed record SessionChange(
    Guid Id, string CourseId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PracticeActivity>))] PracticeActivity Activity, int CorrectAnswers, int TotalQuestions, int XpEarned,
    DateTime CompletedAtUtc);

public sealed record ReviewChange(
    Guid Id, string CourseId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ReviewKind>))] ReviewKind Kind, string Key, int Repetitions, int IntervalDays, double Ease, int Lapses,
    DateTime DueAtUtc, DateTime? LastReviewedAtUtc, DateTime UpdatedAtUtc);

/// <param name="LyricsId">The lyrics' id on LRCLIB (0: unknown). The lyrics themselves never leave the device.</param>
public sealed record SongChange(
    Guid Id, string CourseId, string VideoId, string Title, string Artist, long LyricsId, int LineCount,
    double DurationSeconds, double OffsetSeconds, int LinesDone, int TimesCompleted, DateTime AddedAtUtc,
    DateTime? LastPracticedAtUtc, bool Deleted, DateTime UpdatedAtUtc, string? LineScores = null, int? BestScore = null)
{
    // Older apps don't send these: an empty pass and no trophy yet.
    public string LineScores { get; init; } = LineScores ?? "";
}

public sealed record PreferenceChange(string Key, string Value, DateTime UpdatedAtUtc);

public static class SyncValidation
{
    /// <summary>Checks what a device sent; returns the first problem, or null when it can be stored.</summary>
    public static string? Validate(SyncRequest request)
    {
        var c = request.Changes;
        if (c is null) return "changes are required";
        if (c.Sessions is null || c.Reviews is null || c.Songs is null || c.Preferences is null) return "every list is required";
        if (new[] { c.Sessions.Count, c.Reviews.Count, c.Songs.Count, c.Preferences.Count }.Any(n => n > SyncChanges.MaxPerKind))
            return $"at most {SyncChanges.MaxPerKind} changes of each kind";

        foreach (var s in c.Sessions)
        {
            if (!Text(s.CourseId, 16)) return "session: bad course";
            if (!Enum.IsDefined(s.Activity)) return "session: bad activity";
            if (s.TotalQuestions <= 0 || s.CorrectAnswers < 0 || s.CorrectAnswers > s.TotalQuestions) return "session: bad score";
            if (s.XpEarned != PracticeSession.CalculateXp(s.CorrectAnswers, s.TotalQuestions)) return "session: bad xp";
        }
        foreach (var r in c.Reviews)
        {
            if (!Text(r.CourseId, 16) || !Text(r.Key, 512)) return "review: bad course or key";
            if (!Enum.IsDefined(r.Kind)) return "review: bad kind";
            if (r.Repetitions < 0 || r.IntervalDays < 0 || r.Lapses < 0 || !double.IsFinite(r.Ease)) return "review: bad schedule";
        }
        foreach (var s in c.Songs)
        {
            if (!Text(s.CourseId, 16) || !Text(s.VideoId, 16) || !Text(s.Title, 256) || (s.Artist?.Length ?? 257) > 256)
                return "song: bad course, video, title or artist";
            if (s.LyricsId < 0) return "song: bad lyrics id";
            if (s.LineCount <= 0 || s.LinesDone < 0 || s.TimesCompleted < 0 || !double.IsFinite(s.DurationSeconds)
                || !double.IsFinite(s.OffsetSeconds)) return "song: bad progress";
            if (s.LineScores.Length > 8 * s.LineCount || s.BestScore is < 0 or > 100) return "song: bad score";
        }
        foreach (var p in c.Preferences)
        {
            if (!Text(p.Key, 64) || p.Value is null || p.Value.Length > 1024) return "preference: bad key or value";
        }
        return null;
    }

    private static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max;
}
