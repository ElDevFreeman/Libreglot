using Libreglot.Application.Abstractions;
using Libreglot.Application.Progress;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Progress;

public class ProgressServiceTests
{
    private sealed class FakeRepository : IPracticeSessionRepository
    {
        public List<PracticeSession> Items { get; } = [];

        public Task AddAsync(PracticeSession session, CancellationToken ct = default)
        {
            Items.Add(session);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PracticeSession>> GetByCourseAsync(string courseId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PracticeSession>>(Items.Where(s => s.CourseId == courseId).ToList());

        public Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PracticeSession>>(Items.ToList());
    }

    private static readonly DateTimeOffset Noon = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private static PracticeSession SessionOn(DateTimeOffset when, string courseId = "en-es") =>
        new(courseId, PracticeActivity.WordScramble, 5, 5, when.UtcDateTime);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public async Task Summary_aggregates_xp_accuracy_and_activity()
    {
        var repo = new FakeRepository();
        var service = new ProgressService(repo, TestCourses.Service(), new FixedTime(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));

        await service.RecordAsync(PracticeActivity.IrregularVerbs, 10, 10);
        await service.RecordAsync(PracticeActivity.Dictation, 3, 5);

        var summary = await service.GetSummaryAsync();

        Assert.Equal(120 + 30, summary.TotalXp);
        Assert.Equal(2, summary.Sessions);
        Assert.Equal(13.0 / 15, summary.Accuracy, 3);
        Assert.True(summary.Streak.PracticedToday);
        Assert.Equal(1, summary.Streak.Current);
        Assert.Equal(150, summary.LastSevenDays[^1].Xp);
        Assert.Equal(1, summary.ByActivity.Single(a => a.Activity == PracticeActivity.Dictation).Sessions);
    }

    [Fact]
    public async Task Progress_is_tracked_per_course()
    {
        var repo = new FakeRepository();
        var courses = TestCourses.Service(TestCourses.EnglishForSpanish, TestCourses.FrenchForSpanish);
        var service = new ProgressService(repo, courses, TimeProvider.System);

        await service.RecordAsync(PracticeActivity.WordScramble, 5, 5);
        await courses.SelectAsync("fr-es");

        Assert.Equal(0, (await service.GetSummaryAsync()).TotalXp);
        Assert.Equal("en-es", Assert.Single(repo.Items).CourseId);
    }

    [Fact]
    public async Task Empty_history_gives_level_one()
    {
        var service = new ProgressService(new FakeRepository(), TestCourses.Service(), TimeProvider.System);

        var summary = await service.GetSummaryAsync();

        Assert.Equal(1, summary.Level.Level);
        Assert.Equal(0, summary.Streak.Current);
        Assert.False(summary.Streak.PracticedToday);
    }

    [Fact]
    public async Task First_round_of_the_day_extends_the_streak_and_later_rounds_dont()
    {
        var repo = new FakeRepository();
        repo.Items.Add(SessionOn(Noon.AddDays(-1)));
        var service = new ProgressService(repo, TestCourses.Service(), new FixedTime(Noon));
        StreakStatus? notified = null;
        service.StreakChanged += s => notified = s;

        var first = await service.RecordAsync(PracticeActivity.Dictation, 3, 5);
        var second = await service.RecordAsync(PracticeActivity.Dictation, 5, 5);

        Assert.True(first.StreakExtended);
        Assert.Equal(2, first.Streak.Current);
        Assert.False(second.StreakExtended);
        Assert.Equal(2, notified?.Current);
    }

    [Fact]
    public async Task Streak_is_at_risk_when_only_yesterday_was_practiced()
    {
        var repo = new FakeRepository();
        repo.Items.Add(SessionOn(Noon.AddDays(-2)));
        repo.Items.Add(SessionOn(Noon.AddDays(-1)));
        var service = new ProgressService(repo, TestCourses.Service(), new FixedTime(Noon));

        var streak = await service.GetStreakAsync();

        Assert.Equal(2, streak.Current);
        Assert.True(streak.AtRisk);
        Assert.Equal(7, streak.Week.Count);
        Assert.Equal([false, false, false, false, true, true, false], streak.Week.Select(d => d.Practiced));
    }

    [Fact]
    public async Task Streak_counts_rounds_from_every_course()
    {
        var repo = new FakeRepository();
        repo.Items.Add(SessionOn(Noon.AddDays(-1), "fr-es"));
        repo.Items.Add(SessionOn(Noon, "en-es"));
        var service = new ProgressService(repo, TestCourses.Service(), new FixedTime(Noon));

        var streak = await service.GetStreakAsync();

        Assert.Equal(2, streak.Current);
        Assert.False(streak.AtRisk);
    }
    [Fact]
    public async Task Streak_celebration_is_consumed_only_once_per_day()
    {
        var repo = new FakeRepository();
        var service = new ProgressService(repo, TestCourses.Service(), new FixedTime(Noon));
        var today = DateOnly.FromDateTime(Noon.UtcDateTime);

        Assert.False(service.ConsumeStreakCelebration(today));

        await service.RecordAsync(PracticeActivity.Dictation, 5, 5);

        Assert.True(service.ConsumeStreakCelebration(today));
        Assert.False(service.ConsumeStreakCelebration(today));

        await service.RecordAsync(PracticeActivity.Dictation, 5, 5);

        Assert.False(service.ConsumeStreakCelebration(today));
    }
}