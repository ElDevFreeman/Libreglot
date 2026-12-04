using Libreglot.Domain.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Abstractions;

public interface ICourseCatalog
{
    Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default);
}

/// <summary>
/// Who owns the progress and preferences being read or written. On a device it is the single local learner ("");
/// on the web it is the signed-in account or an anonymous guest.
/// </summary>
public interface IUserContext
{
    ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default);
}

/// <summary>Small key/value settings of the current learner (e.g. the selected course).</summary>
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

    /// <summary>The lesson split into sections, with its dialogue, vocabulary and exercises as data.</summary>
    Task<Lessons.LessonDocument?> GetDocumentAsync(string courseId, string slug, CancellationToken ct = default);
}

public interface IIrregularVerbRepository
{
    Task<IReadOnlyList<IrregularVerb>> GetAllAsync(string courseId, CancellationToken ct = default);
}

public interface IVocabularyRepository
{
    Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default);
}

/// <summary>Pictures chosen by hand for rows of the lessons' tables (see <see cref="Lessons.LessonPictures"/>).</summary>
public interface ILessonPictureRepository
{
    /// <summary>Picture by term, as the table writes it without Markdown formatting.</summary>
    Task<IReadOnlyDictionary<string, string>> GetAllAsync(string courseId, CancellationToken ct = default);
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

/// <summary>Review queue of the current learner (see <see cref="IUserContext"/>).</summary>
public interface IReviewRepository
{
    Task<IReadOnlyList<ReviewItem>> GetByCourseAsync(string courseId, CancellationToken ct = default);
    Task<ReviewItem?> FindAsync(string courseId, ReviewKind kind, string key, CancellationToken ct = default);

    /// <summary>Inserts or updates.</summary>
    Task SaveAsync(ReviewItem item, CancellationToken ct = default);
}

/// <summary>Song library of the current learner (see <see cref="IUserContext"/>).</summary>
public interface ISongRepository
{
    Task<IReadOnlyList<Song>> GetByCourseAsync(string courseId, CancellationToken ct = default);
    Task<Song?> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>Inserts or updates.</summary>
    Task SaveAsync(Song song, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Moves everything a guest did to the account they just signed in to.</summary>
public interface IProgressTransfer
{
    /// <summary>Sessions and review items are moved; preferences only fill keys the account doesn't have yet.</summary>
    Task TransferAsync(string fromOwnerId, string toOwnerId, CancellationToken ct = default);
}
