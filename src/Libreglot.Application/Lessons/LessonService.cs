using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Lessons;

public sealed record LessonDetail(Lesson Lesson, LessonDocument Document, Lesson? Previous = null, Lesson? Next = null);

public sealed class LessonService(ILessonRepository repository, CourseService courses, IPreferenceStore preferences)
{
    /// <summary>Preference that holds the slug of the last lesson opened in the course.</summary>
    public static string LastLessonKey(string courseId) => $"last-lesson:{courseId}";

    /// <summary>Remembers the lesson as the one to continue from (the home page's "Empezar lecciones").</summary>
    public async Task RememberOpenedAsync(string slug, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        await preferences.SetAsync(LastLessonKey(course.Id), slug, ct);
    }

    /// <summary>The last lesson opened in the current course, or its first lesson; null when it has none.</summary>
    public async Task<Lesson?> GetResumeLessonAsync(CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lessons = await repository.GetAllAsync(course.Id, ct);
        var last = await preferences.GetAsync(LastLessonKey(course.Id), ct);
        return lessons.FirstOrDefault(l => l.Slug == last) ?? lessons.FirstOrDefault();
    }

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
