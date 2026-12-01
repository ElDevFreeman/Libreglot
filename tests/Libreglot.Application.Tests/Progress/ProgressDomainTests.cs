using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Domain.Progress;

namespace Libreglot.Application.Tests.Progress;

public class ProgressDomainTests
{
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(99, 1, 99)]
    [InlineData(100, 2, 0)]
    [InlineData(299, 2, 199)]
    [InlineData(300, 3, 0)]
    public void Level_grows_with_xp(int xp, int expectedLevel, int expectedInto)
    {
        var level = LearnerLevel.FromXp(xp);

        Assert.Equal(expectedLevel, level.Level);
        Assert.Equal(expectedInto, level.XpIntoLevel);
        Assert.Equal(expectedLevel * LearnerLevel.XpStep, level.XpForNextLevel);
    }

    [Fact]
    public void Perfect_round_earns_bonus()
    {
        Assert.Equal(10 * 10 + 20, PracticeSession.CalculateXp(10, 10));
        Assert.Equal(9 * 10, PracticeSession.CalculateXp(9, 10));
    }

    [Fact]
    public void Session_rejects_more_correct_than_total()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PracticeSession("en-es", PracticeActivity.Dictation, 6, 5, DateTime.UtcNow));
    }

    private static readonly DateOnly Today = new(2026, 12, 10);

    [Fact]
    public void Streak_counts_consecutive_days_ending_today()
    {
        var streak = StreakCalculator.Calculate([Today.AddDays(-2), Today.AddDays(-1), Today], Today);

        Assert.Equal(3, streak.Current);
        Assert.Equal(3, streak.Best);
    }

    [Fact]
    public void Streak_survives_until_end_of_next_day()
    {
        var streak = StreakCalculator.Calculate([Today.AddDays(-2), Today.AddDays(-1)], Today);

        Assert.Equal(2, streak.Current);
    }

    [Fact]
    public void Streak_breaks_after_missed_day_but_keeps_best()
    {
        var days = new[] { Today.AddDays(-10), Today.AddDays(-9), Today.AddDays(-8), Today.AddDays(-3) };

        var streak = StreakCalculator.Calculate(days, Today);

        Assert.Equal(0, streak.Current);
        Assert.Equal(3, streak.Best);
    }

    [Fact]
    public void Same_day_counted_once()
    {
        var streak = StreakCalculator.Calculate([Today, Today, Today], Today);

        Assert.Equal(1, streak.Current);
    }
}
