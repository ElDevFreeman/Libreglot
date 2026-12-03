using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

/// <summary>One completed round of any activity. XP, levels and streaks are derived from these.</summary>
public sealed class PracticeSession : Entity
{
    public const int XpPerCorrectAnswer = 10;
    public const int PerfectRoundBonus = 20;

    private PracticeSession()
    {
    }

    public PracticeSession(string courseId, PracticeActivity activity, int correctAnswers, int totalQuestions, DateTime completedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courseId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalQuestions);
        ArgumentOutOfRangeException.ThrowIfNegative(correctAnswers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(correctAnswers, totalQuestions);

        CourseId = courseId;
        Activity = activity;
        CorrectAnswers = correctAnswers;
        TotalQuestions = totalQuestions;
        CompletedAtUtc = DateTime.SpecifyKind(completedAtUtc, DateTimeKind.Utc);
        XpEarned = CalculateXp(correctAnswers, totalQuestions);
    }

    /// <summary>Course the round belongs to, e.g. "en-es".</summary>
    public string CourseId { get; private set; } = "";

    public PracticeActivity Activity { get; private set; }
    public int CorrectAnswers { get; private set; }
    public int TotalQuestions { get; private set; }
    public int XpEarned { get; private set; }
    public DateTime CompletedAtUtc { get; private set; }

    public double Accuracy => (double)CorrectAnswers / TotalQuestions;

    /// <summary>Rebuilds a session saved outside the database (the browser's storage).</summary>
    public static PracticeSession Restore(Guid id, string courseId, PracticeActivity activity, int correctAnswers, int totalQuestions,
        DateTime completedAtUtc) =>
        new(courseId, activity, correctAnswers, totalQuestions, completedAtUtc) { Id = id };

    public static int CalculateXp(int correctAnswers, int totalQuestions) =>
        correctAnswers * XpPerCorrectAnswer + (correctAnswers == totalQuestions ? PerfectRoundBonus : 0);
}
