using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Lessons;

public sealed record LessonDetail(Lesson Lesson, LessonDocument Document, Lesson? Previous = null, Lesson? Next = null);

public sealed class LessonService(ILessonRepository repository, CourseService courses)
{
    public async Task<IReadOnlyList<Lesson>> GetCatalogAsync(CefrLevel? level = null, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lessons = await repository.GetAllAsync(course.Id, ct);
        return level is null ? lessons : lessons.Where(l => l.Level == level).ToList();
    }

    /// <summary>Course units in lesson order (lessons that carry a unit number in lessons.json).</summary>
    public async Task<IReadOnlyList<CourseUnit>> GetUnitsAsync(CefrLevel? level = null, CancellationToken ct = default) =>
        (await GetCatalogAsync(level, ct))
            .Where(l => l.Unit is not null)
            .Select(l => new CourseUnit(l.Level, l.Unit!.Value, l.Title, l.Slug))
            .ToList();

    public async Task<LessonDetail?> GetLessonAsync(string slug, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lessons = await repository.GetAllAsync(course.Id, ct);
        var index = lessons.ToList().FindIndex(l => l.Slug == slug);
        if (index < 0) return null;

        var document = await repository.GetDocumentAsync(course.Id, slug, ct);
        return document is null
            ? null
            : new LessonDetail(lessons[index], document, index > 0 ? lessons[index - 1] : null, index + 1 < lessons.Count ? lessons[index + 1] : null);
    }
}
