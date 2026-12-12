using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Content;

internal sealed class ContentCourseCatalog(ContentStore store) : ICourseCatalog
{
    private IReadOnlyList<Course>? _courses;

    public async Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default)
    {
        if (_courses is not null) return _courses;

        var courses = new List<Course>();
        foreach (var id in await store.GetCourseIdsAsync(ct))
        {
            var dto = (await store.ReadAsync<CourseDto>(id, "course.json", ct))!;
            var course = new Course(ToLanguage(dto.Target), ToLanguage(dto.Native), dto.Title,
                dto.Description ?? "", dto.Greeting ?? "", dto.Speakers);
            if (course.Id != id)
                throw new InvalidDataException($"Folder 'content/{id}' must be named '{course.Id}' (target-native).");
            courses.Add(course);
        }
        return _courses = courses;
    }

    private static Language ToLanguage(LanguageDto dto) => new(dto.Code, dto.Name, dto.SpeechLocale ?? dto.Code);
}

/// <summary>course.json: "speakers" (display names) and "genders" ("female" / "male" of every voice, minor roles too).</summary>
internal sealed class ContentCourseCastRepository(ContentStore store) : ICourseCastRepository
{
    public async Task<CourseCast> GetAsync(string courseId, CancellationToken ct = default)
    {
        var dto = await store.ReadAsync<CourseDto>(courseId, "course.json", ct);
        if (dto is null) return CourseCast.Empty;
        var genders = (dto.Genders ?? []).ToDictionary(kv => kv.Key, kv => Enum.TryParse<VoiceGender>(kv.Value, ignoreCase: true, out var g) ? g : VoiceGender.Unknown);
        return new CourseCast(dto.Speakers, genders);
    }
}

internal sealed class ContentLessonRepository(ContentStore store) : ILessonRepository
{
    private readonly ConcurrentDictionary<string, string?> _html = new();
    private readonly ConcurrentDictionary<string, LessonDocument?> _documents = new();

    public Task<IReadOnlyList<Lesson>> GetAllAsync(string courseId, CancellationToken ct = default) => LoadAsync(courseId, ct);

    public async Task<Lesson?> GetBySlugAsync(string courseId, string slug, CancellationToken ct = default) =>
        (await LoadAsync(courseId, ct)).FirstOrDefault(l => l.Slug == slug);

    public async Task<string?> GetContentHtmlAsync(string courseId, string slug, CancellationToken ct = default)
    {
        var key = $"{courseId}/{slug}";
        if (_html.TryGetValue(key, out var html)) return html;

        var md = await store.ReadTextAsync(courseId, $"lessons/{slug}.md", ct);
        return _html[key] = md is null ? null : LessonParser.ToHtml(md);
    }

    public async Task<LessonDocument?> GetDocumentAsync(string courseId, string slug, CancellationToken ct = default)
    {
        var key = $"{courseId}/{slug}";
        if (_documents.TryGetValue(key, out var document)) return document;

        var md = await store.ReadTextAsync(courseId, $"lessons/{slug}.md", ct);
        return _documents[key] = md is null ? null : LessonParser.Parse(md);
    }

    // Order in lessons.json is the order shown to the learner.
    private async Task<IReadOnlyList<Lesson>> LoadAsync(string courseId, CancellationToken ct) =>
        (await store.ReadListAsync<LessonDto>(courseId, "lessons.json", ct))
            .Select((l, i) => new Lesson(l.Slug, l.Title, l.Summary ?? "", l.Level, l.Category, i + 1, l.Unit))
            .ToList();
}

internal sealed class ContentDictationRepository(ContentStore store) : IDictationRepository
{
    public async Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
        (await store.ReadListAsync<DictationDto>(courseId, "dictation.json", ct))
            .Where(p => level is null || p.Level == level)
            .Select(p => new DictationPhrase(p.Text, p.Translation ?? "", p.Context ?? "", p.Level, p.Speaker, p.Unit))
            .ToList();
}

internal sealed class ContentSentenceRepository(ContentStore store) : ISentenceRepository
{
    public async Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
        (await store.ReadListAsync<SentenceDto>(courseId, "sentences.json", ct))
            .Where(s => level is null || s.Level == level)
            .Select(s => new SentenceExercise(s.Sentence, s.Translation ?? "", s.Level, s.Unit))
            .ToList();
}

internal sealed class ContentVocabularyRepository(ContentStore store) : IVocabularyRepository
{
    public async Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        (await store.ReadListAsync<VocabularyDto>(courseId, "vocabulary.json", ct))
            .Select(w => new VocabularyWord(w.Term, w.Translation ?? "", w.Topic ?? "", w.Level, w.Unit, w.Image, w.Description, w.Exact))
            .ToList();
}

internal sealed class ContentLessonPictureRepository(ContentStore store) : ILessonPictureRepository
{
    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        (await store.ReadListAsync<LessonPictureDto>(courseId, "lesson-pictures.json", ct))
            .GroupBy(p => p.Term)
            .ToDictionary(g => g.Key, g => g.Last().Image.Trim().ToLowerInvariant());
}

internal sealed class ContentIrregularVerbRepository(ContentStore store) : IIrregularVerbRepository
{
    public async Task<IReadOnlyList<IrregularVerb>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        (await store.ReadListAsync<IrregularVerbDto>(courseId, "irregular-verbs.json", ct))
            .Select(v => new IrregularVerb(v.Base, v.PastSimple, v.PastParticiple, v.Translation ?? "", v.Level, v.Unit))
            .ToList();
}
