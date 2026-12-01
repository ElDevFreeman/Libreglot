namespace Libreglot.Domain.Progress;

/// <summary>Level 1 starts at 0 XP; going from level n to n+1 costs 100·n XP.</summary>
public sealed record LearnerLevel(int Level, int XpIntoLevel, int XpForNextLevel)
{
    public const int XpStep = 100;

    public double ProgressPercent => XpForNextLevel == 0 ? 0 : 100.0 * XpIntoLevel / XpForNextLevel;

    public static LearnerLevel FromXp(int totalXp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalXp);

        var level = 1;
        var remaining = totalXp;
        while (remaining >= level * XpStep)
        {
            remaining -= level * XpStep;
            level++;
        }

        return new LearnerLevel(level, remaining, level * XpStep);
    }
}
