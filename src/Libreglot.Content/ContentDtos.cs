using Libreglot.Domain.Enums;

namespace Libreglot.Content;

// Shapes of the JSON files in Courses/{courseId}/. Kept separate from the domain so the file format can evolve.

internal sealed record LanguageDto(string Code, string Name, string? SpeechLocale);

internal sealed record CourseDto(LanguageDto Target, LanguageDto Native, string Title, string? Description, string? Greeting,
    Dictionary<string, string>? Speakers = null, Dictionary<string, string>? Genders = null);

internal sealed record LessonDto(string Slug, string Title, string? Summary, CefrLevel Level, LessonCategory Category, int? Unit = null);

internal sealed record DictationDto(string Text, string? Translation, string? Context, CefrLevel Level, string? Speaker = null, int? Unit = null);

internal sealed record SentenceDto(string Sentence, string? Translation, CefrLevel Level, int? Unit = null);

internal sealed record VocabularyDto(string Term, string? Translation, string? Topic, CefrLevel Level, int? Unit = null,
    string? Image = null, string? Description = null, bool Exact = false);

internal sealed record LessonPictureDto(string Term, string Image);

internal sealed record IrregularVerbDto(string Base, string PastSimple, string PastParticiple, string? Translation, CefrLevel Level, int? Unit = null);
