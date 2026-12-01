using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Lessons;

public sealed record LessonDetail(Lesson Lesson, string Html);

public sealed class LessonService(ILessonRepository repository)
{
    public async Task<IReadOnlyList<Lesson>> GetCatalogAsync(CefrLevel? level = null, CancellationToken ct = default)
    {
        var lessons = await repository.GetAllAsync(ct);
        return level is null ? lessons : lessons.Where(l => l.Level == level).ToList();
    }

    public async Task<LessonDetail?> GetLessonAsync(string slug, CancellationToken ct = default)
    {
        var lesson = await repository.GetBySlugAsync(slug, ct);
        if (lesson is null) return null;

        var html = await repository.GetContentHtmlAsync(slug, ct);
        return html is null ? null : new LessonDetail(lesson, html);
    }
}
