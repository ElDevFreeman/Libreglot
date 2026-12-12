using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Domain.Progress;

namespace Libreglot.Application.Progress;

public sealed record ActivityStats(PracticeActivity Activity, int Sessions, double Accuracy, int Xp);

public sealed record DailyXp(DateOnly Day, int Xp);

public sealed record StreakDay(DateOnly Day, bool Practiced);

/// <summary>
/// Daily streak across all courses: any finished round on a day keeps it going.
/// </summary>
/// <param name="Week">The last seven days, ending today.</param>
public sealed record StreakStatus(int Current, int Best, bool PracticedToday, IReadOnlyList<StreakDay> Week)
{
    /// <summary>There's a streak, but it's lost unless the learner practices today.</summary>
    public bool AtRisk => Current > 0 && !PracticedToday;
}

/// <param name="StreakExtended">This was the first round of the day, so the streak just grew.</param>
public sealed record RecordedSession(PracticeSession Session, StreakStatus Streak, bool StreakExtended);

public sealed record ProgressSummary(
    int TotalXp,
    LearnerLevel Level,
    StreakStatus Streak,
    int Sessions,
    double Accuracy,
    IReadOnlyList<ActivityStats> ByActivity,
    IReadOnlyList<DailyXp> LastSevenDays)
{
    /// <summary>XP earned over the last seven days, today included.</summary>
    public int WeekXp => LastSevenDays.Sum(d => d.Xp);

    /// <summary>Days of the last seven with at least some XP.</summary>
    public int ActiveDaysThisWeek => LastSevenDays.Count(d => d.Xp > 0);

    /// <summary>The day of the last seven with the most XP (earliest on ties), or null if nothing was earned.</summary>
    public DailyXp? BestDay => LastSevenDays.Where(d => d.Xp > 0).OrderByDescending(d => d.Xp).FirstOrDefault();

    /// <summary>Activities with at least one round; they come first in <see cref="ByActivity"/>.</summary>
    public int PlayedActivities => ByActivity.Count(a => a.Sessions > 0);
}

public sealed class ProgressService(IPracticeSessionRepository repository, CourseService courses, TimeProvider time)
{
    /// <summary>Raised after a round is recorded, so streak indicators can refresh.</summary>
    public event Action<StreakStatus>? StreakChanged;

    // Keeps the celebration pending until the streak card is displayed.
    private DateOnly? _pendingStreakCelebration;

    /// <summary>
    /// Consumes the pending streak celebration for the specified day,
    /// preventing the animation from playing more than once.
    /// </summary>
    public bool ConsumeStreakCelebration(DateOnly day)
    {
        if (_pendingStreakCelebration != day)
            return false;

        _pendingStreakCelebration = null;
        return true;
    }

    public async Task<RecordedSession> RecordAsync(PracticeActivity activity, int correct, int total, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var before = await GetStreakAsync(ct);

        var session = new PracticeSession(course.Id, activity, correct, total, time.GetUtcNow().UtcDateTime);
        await repository.AddAsync(session, ct);

        var after = await GetStreakAsync(ct);

        // Queue a celebration only after the first completed round of the day.
        if (!before.PracticedToday && after.PracticedToday)
            _pendingStreakCelebration = after.Week[^1].Day;

        StreakChanged?.Invoke(after);
        return new RecordedSession(session, after, !before.PracticedToday);
    }

    /// <summary>Re-reads the streak after progress arrived from elsewhere (another device).</summary>
    public async Task RefreshAsync(CancellationToken ct = default) => StreakChanged?.Invoke(await GetStreakAsync(ct));

    public async Task<StreakStatus> GetStreakAsync(CancellationToken ct = default)
    {
        var sessions = await repository.GetAllAsync(ct);
        var today = Today();
        var days = sessions.Select(s => ToLocalDay(s.CompletedAtUtc)).ToHashSet();
        var streak = StreakCalculator.Calculate(days, today);

        var week = Enumerable.Range(0, 7)
            .Select(offset => today.AddDays(offset - 6))
            .Select(day => new StreakDay(day, days.Contains(day)))
            .ToList();

        return new StreakStatus(streak.Current, streak.Best, days.Contains(today), week);
    }

    public async Task<ProgressSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var sessions = await repository.GetByCourseAsync(course.Id, ct);
        var today = Today();

        var totalXp = sessions.Sum(s => s.XpEarned);
        var totalQuestions = sessions.Sum(s => s.TotalQuestions);

        var byActivity = Enum.GetValues<PracticeActivity>()
            .Select(a =>
            {
                var items = sessions.Where(s => s.Activity == a).ToList();
                var questions = items.Sum(s => s.TotalQuestions);
                return new ActivityStats(a, items.Count,
                    questions == 0 ? 0 : (double)items.Sum(s => s.CorrectAnswers) / questions,
                    items.Sum(s => s.XpEarned));
            })
            // Played activities first (most XP, then most rounds); unplayed keep catalog order.
            .OrderByDescending(a => a.Sessions > 0)
            .ThenByDescending(a => a.Xp)
            .ThenByDescending(a => a.Sessions)
            .ToList();

        var lastSevenDays = Enumerable.Range(0, 7)
            .Select(offset => today.AddDays(offset - 6))
            .Select(day => new DailyXp(day, sessions.Where(s => ToLocalDay(s.CompletedAtUtc) == day).Sum(s => s.XpEarned)))
            .ToList();

        return new ProgressSummary(
            totalXp,
            LearnerLevel.FromXp(totalXp),
            await GetStreakAsync(ct),
            sessions.Count,
            totalQuestions == 0 ? 0 : (double)sessions.Sum(s => s.CorrectAnswers) / totalQuestions,
            byActivity,
            lastSevenDays);
    }

    private DateOnly Today() => ToLocalDay(time.GetUtcNow().UtcDateTime);

    private DateOnly ToLocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), time.LocalTimeZone));
}