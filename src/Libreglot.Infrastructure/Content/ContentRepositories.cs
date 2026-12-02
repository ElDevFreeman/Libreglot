using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Markdig;

namespace Libreglot.Infrastructure.Content;

internal sealed class ContentCourseCatalog(ContentStore store) : ICourseCatalog
{
    private IReadOnlyList<Course>? _courses;

    public Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult(_courses ??= store.CourseIds
            .Select(id => (id, dto: store.Read<CourseDto>(id, "course.json")!))
            .Select(x =>
            {
                var course = new Course(ToLanguage(x.dto.Target), ToLanguage(x.dto.Native), x.dto.Title,
                    x.dto.Description ?? "", x.dto.Greeting ?? "", x.dto.Speakers);
                if (course.Id != x.id)
                    throw new InvalidDataException($"Folder 'content/{x.id}' must be named '{course.Id}' (target-native).");
                return course;
            })
            .ToList());

    private static Language ToLanguage(LanguageDto dto) => new(dto.Code, dto.Name, dto.SpeechLocale ?? dto.Code);
}

internal sealed class ContentLessonRepository(ContentStore store) : ILessonRepository
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    private readonly ConcurrentDictionary<string, string?> _html = new();

    public Task<IReadOnlyList<Lesson>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        Task.FromResult(Load(courseId));

    public Task<Lesson?> GetBySlugAsync(string courseId, string slug, CancellationToken ct = default) =>
        Task.FromResult(Load(courseId).FirstOrDefault(l => l.Slug == slug));

    public Task<string?> GetContentHtmlAsync(string courseId, string slug, CancellationToken ct = default) =>
        Task.FromResult(_html.GetOrAdd($"{courseId}/{slug}", _ =>
            store.ReadText(courseId, $"lessons/{slug}.md") is { } md ? Markdown.ToHtml(md, Pipeline) : null));

    // Order in lessons.json is the order shown to the learner.
    private IReadOnlyList<Lesson> Load(string courseId) =>
        store.ReadList<LessonDto>(courseId, "lessons.json")
            .Select((l, i) => new Lesson(l.Slug, l.Title, l.Summary ?? "", l.Level, l.Category, i + 1, l.Unit))
            .ToList();
}

internal sealed class ContentDictationRepository(ContentStore store) : IDictationRepository
{
    public Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DictationPhrase>>(store.ReadList<DictationDto>(courseId, "dictation.json")
            .Where(p => level is null || p.Level == level)
            .Select(p => new DictationPhrase(p.Text, p.Translation ?? "", p.Context ?? "", p.Level, p.Speaker, p.Unit))
            .ToList());
}

internal sealed class ContentSentenceRepository(ContentStore store) : ISentenceRepository
{
    public Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SentenceExercise>>(store.ReadList<SentenceDto>(courseId, "sentences.json")
            .Where(s => level is null || s.Level == level)
            .Select(s => new SentenceExercise(s.Sentence, s.Translation ?? "", s.Level, s.Unit))
            .ToList());
}

internal sealed class ContentVocabularyRepository(ContentStore store) : IVocabularyRepository
{
    public Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VocabularyWord>>(store.ReadList<VocabularyDto>(courseId, "vocabulary.json")
            .Select(w => new VocabularyWord(w.Term, w.Translation ?? "", w.Topic ?? "", w.Level, w.Unit, w.Image, w.Description))
            .ToList());
}

internal sealed class ContentIrregularVerbRepository(ContentStore store) : IIrregularVerbRepository
{
    public Task<IReadOnlyList<IrregularVerb>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<IrregularVerb>>(store.ReadList<IrregularVerbDto>(courseId, "irregular-verbs.json")
            .Select(v => new IrregularVerb(v.Base, v.PastSimple, v.PastParticiple, v.Translation ?? "", v.Level, v.Unit))
            .ToList());
}
