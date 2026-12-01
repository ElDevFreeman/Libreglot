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

        public Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PracticeSession>>(Items);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public async Task Summary_aggregates_xp_accuracy_and_activity()
    {
        var repo = new FakeRepository();
        var service = new ProgressService(repo, new FixedTime(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));

        await service.RecordAsync(PracticeActivity.IrregularVerbs, 10, 10);
        await service.RecordAsync(PracticeActivity.Dictation, 3, 5);

        var summary = await service.GetSummaryAsync();

        Assert.Equal(120 + 30, summary.TotalXp);
        Assert.Equal(2, summary.Sessions);
        Assert.Equal(13.0 / 15, summary.Accuracy, 3);
        Assert.True(summary.PracticedToday);
        Assert.Equal(1, summary.Streak.Current);
        Assert.Equal(150, summary.LastSevenDays[^1].Xp);
        Assert.Equal(1, summary.ByActivity.Single(a => a.Activity == PracticeActivity.Dictation).Sessions);
    }

    [Fact]
    public async Task Empty_history_gives_level_one()
    {
        var service = new ProgressService(new FakeRepository(), TimeProvider.System);

        var summary = await service.GetSummaryAsync();

        Assert.Equal(1, summary.Level.Level);
        Assert.Equal(0, summary.Streak.Current);
        Assert.False(summary.PracticedToday);
    }
}
