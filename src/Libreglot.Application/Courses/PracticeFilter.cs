using Libreglot.Domain.Enums;

namespace Libreglot.Application.Courses;

/// <summary>A unit of the course as listed in lessons.json. Units are numbered per level (A1 unit 1, A2 unit 1…).</summary>
public sealed record CourseUnit(CefrLevel Level, int Number, string Title, string LessonSlug);

/// <summary>What to practice: everything, one level, or one unit of a level.</summary>
public sealed record PracticeFilter(CefrLevel? Level = null, int? Unit = null)
{
    public static PracticeFilter All { get; } = new();

    public bool Matches(CefrLevel level, int? unit) =>
        (Level is null || Level == level) && (Unit is null || Unit == unit);

    /// <summary>Everything learned up to this point: earlier levels, plus earlier units of the same level.</summary>
    public bool IncludesUpTo(CefrLevel level, int? unit) =>
        Level is null
        || level < Level
        || (level == Level && (Unit is null || unit is null || unit <= Unit));
}
