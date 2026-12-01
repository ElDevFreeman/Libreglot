using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class Lesson : Entity
{
    public Lesson(string slug, string title, string summary, CefrLevel level, LessonCategory category, int order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        Slug = slug;
        Title = title;
        Summary = summary;
        Level = level;
        Category = category;
        Order = order;
    }

    public string Slug { get; }
    public string Title { get; }
    public string Summary { get; }
    public CefrLevel Level { get; }
    public LessonCategory Category { get; }
    public int Order { get; }
}
