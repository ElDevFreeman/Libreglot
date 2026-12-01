using Libreglot.Domain.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Abstractions;

public interface ICourseCatalog
{
    Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default);
}

/// <summary>Small key/value settings kept on the device (e.g. the selected course).</summary>
public interface IPreferenceStore
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string value, CancellationToken ct = default);
}

public interface ILessonRepository
{
    Task<IReadOnlyList<Lesson>> GetAllAsync(string courseId, CancellationToken ct = default);
    Task<Lesson?> GetBySlugAsync(string courseId, string slug, CancellationToken ct = default);

    /// <summary>Returns the lesson body already rendered as HTML.</summary>
    Task<string?> GetContentHtmlAsync(string courseId, string slug, CancellationToken ct = default);
}

public interface IIrregularVerbRepository
{
    Task<IReadOnlyList<IrregularVerb>> GetAllAsync(string courseId, CancellationToken ct = default);
}

public interface IVocabularyRepository
{
    Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default);
}

public interface IDictationRepository
{
    Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default);
}

public interface ISentenceRepository
{
    Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default);
}

public interface IPracticeSessionRepository
{
    Task AddAsync(PracticeSession session, CancellationToken ct = default);
    Task<IReadOnlyList<PracticeSession>> GetByCourseAsync(string courseId, CancellationToken ct = default);
    Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default);
}
