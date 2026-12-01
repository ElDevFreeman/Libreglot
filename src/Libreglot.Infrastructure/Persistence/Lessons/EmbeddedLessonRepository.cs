using System.Collections.Concurrent;
using System.Reflection;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Markdig;

namespace Libreglot.Infrastructure.Persistence.Lessons;

/// <summary>
/// Lessons are Markdown files embedded in this assembly (Content/Lessons/{slug}.md).
/// To add a lesson: drop a new .md file there and register it in <see cref="Catalog"/>.
/// </summary>
internal sealed class EmbeddedLessonRepository : ILessonRepository
{
    private static readonly IReadOnlyList<Lesson> Catalog =
    [
        new("verb-to-be", "The verb \"to be\"", "Am, is, are: el verbo más importante del inglés.", CefrLevel.A1, LessonCategory.Verbs, 1),
        new("present-simple", "Present Simple", "Rutinas, hábitos y verdades generales.", CefrLevel.A1, LessonCategory.Tenses, 2),
        new("past-simple", "Past Simple", "Acciones terminadas en el pasado: verbos regulares e irregulares.", CefrLevel.A2, LessonCategory.Tenses, 3),
        new("phrasal-verbs-basics", "Phrasal Verbs: lo básico", "Verbo + partícula: get up, look for, give up…", CefrLevel.B1, LessonCategory.Verbs, 4),
    ];

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    private readonly ConcurrentDictionary<string, string?> _htmlCache = new();

    public Task<IReadOnlyList<Lesson>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Lesson>>(Catalog.OrderBy(l => l.Order).ToList());

    public Task<Lesson?> GetBySlugAsync(string slug, CancellationToken ct = default) =>
        Task.FromResult(Catalog.FirstOrDefault(l => l.Slug == slug));

    public Task<string?> GetContentHtmlAsync(string slug, CancellationToken ct = default) =>
        Task.FromResult(_htmlCache.GetOrAdd(slug, Load));

    private static string? Load(string slug)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith($".Lessons.{slug}.md", StringComparison.OrdinalIgnoreCase));

        if (resourceName is null) return null;

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return Markdown.ToHtml(reader.ReadToEnd(), Pipeline);
    }
}
