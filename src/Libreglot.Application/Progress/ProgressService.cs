using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Domain.Progress;

namespace Libreglot.Application.Progress;

public sealed record ActivityStats(PracticeActivity Activity, int Sessions, double Accuracy, int Xp);

public sealed record DailyXp(DateOnly Day, int Xp);

public sealed record ProgressSummary(
    int TotalXp,
    LearnerLevel Level,
    Streak Streak,
    int Sessions,
    double Accuracy,
    bool PracticedToday,
    IReadOnlyList<ActivityStats> ByActivity,
    IReadOnlyList<DailyXp> LastSevenDays);

public sealed class ProgressService(IPracticeSessionRepository repository, CourseService courses, TimeProvider time)
{
    public async Task<PracticeSession> RecordAsync(PracticeActivity activity, int correct, int total, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var session = new PracticeSession(course.Id, activity, correct, total, time.GetUtcNow().UtcDateTime);
        await repository.AddAsync(session, ct);
        return session;
    }

    public async Task<ProgressSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var sessions = await repository.GetByCourseAsync(course.Id, ct);
        var today = ToLocalDay(time.GetUtcNow().UtcDateTime);
        var days = sessions.Select(s => ToLocalDay(s.CompletedAtUtc)).ToList();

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
            .ToList();

        var lastSevenDays = Enumerable.Range(0, 7)
            .Select(offset => today.AddDays(offset - 6))
            .Select(day => new DailyXp(day, sessions.Where(s => ToLocalDay(s.CompletedAtUtc) == day).Sum(s => s.XpEarned)))
            .ToList();

        return new ProgressSummary(
            totalXp,
            LearnerLevel.FromXp(totalXp),
            StreakCalculator.Calculate(days, today),
            sessions.Count,
            totalQuestions == 0 ? 0 : (double)sessions.Sum(s => s.CorrectAnswers) / totalQuestions,
            days.Contains(today),
            byActivity,
            lastSevenDays);
    }

    private DateOnly ToLocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), time.LocalTimeZone));
}
