namespace Libreglot.Domain.Progress;

public readonly record struct Streak(int Current, int Best);

public static class StreakCalculator
{
    /// <summary>
    /// The current streak stays alive if the learner practiced today or yesterday,
    /// so it doesn't reset in the morning before they've had a chance to practice.
    /// </summary>
    public static Streak Calculate(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var days = activeDays.Distinct().Order().ToList();
        if (days.Count == 0) return new Streak(0, 0);

        int best = 1, run = 1;
        for (var i = 1; i < days.Count; i++)
        {
            run = days[i].DayNumber - days[i - 1].DayNumber == 1 ? run + 1 : 1;
            best = Math.Max(best, run);
        }

        var last = days[^1];
        var current = today.DayNumber - last.DayNumber <= 1 ? run : 0;

        return new Streak(current, best);
    }
}
