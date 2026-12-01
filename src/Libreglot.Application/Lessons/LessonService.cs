using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Lessons;

public sealed record LessonDetail(Lesson Lesson, string Html);

public sealed class LessonService(ILessonRepository repository, CourseService courses)
{
    public async Task<IReadOnlyList<Lesson>> GetCatalogAsync(CefrLevel? level = null, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lessons = await repository.GetAllAsync(course.Id, ct);
        return level is null ? lessons : lessons.Where(l => l.Level == level).ToList();
    }

    public async Task<LessonDetail?> GetLessonAsync(string slug, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lesson = await repository.GetBySlugAsync(course.Id, slug, ct);
        if (lesson is null) return null;

        var html = await repository.GetContentHtmlAsync(course.Id, slug, ct);
        return html is null ? null : new LessonDetail(lesson, html);
    }
}
