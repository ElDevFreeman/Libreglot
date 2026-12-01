using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Abstractions;

public interface ILessonRepository
{
    Task<IReadOnlyList<Lesson>> GetAllAsync(CancellationToken ct = default);
    Task<Lesson?> GetBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>Returns the lesson body already rendered as HTML.</summary>
    Task<string?> GetContentHtmlAsync(string slug, CancellationToken ct = default);
}

public interface IIrregularVerbRepository
{
    Task<IReadOnlyList<IrregularVerb>> GetAllAsync(CancellationToken ct = default);
}

public interface IVocabularyRepository
{
    Task<IReadOnlyList<VocabularyWord>> GetAllAsync(CancellationToken ct = default);
}

public interface IDictationRepository
{
    Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(CefrLevel? level, CancellationToken ct = default);
}

public interface ISentenceRepository
{
    Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(CefrLevel? level, CancellationToken ct = default);
}

public interface IPracticeSessionRepository
{
    Task AddAsync(PracticeSession session, CancellationToken ct = default);
    Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default);
}
