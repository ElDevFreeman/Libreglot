using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class Lesson : Entity
{
    public Lesson(string slug, string title, string summary, CefrLevel level, LessonCategory category, int order, int? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        Slug = slug;
        Title = title;
        Summary = summary;
        Level = level;
        Category = category;
        Order = order;
        Unit = unit;
    }

    public string Slug { get; }
    public string Title { get; }
    public string Summary { get; }
    public CefrLevel Level { get; }
    public LessonCategory Category { get; }
    public int Order { get; }

    /// <summary>Course unit it belongs to (numbered per level), if any.</summary>
    public int? Unit { get; }
}
