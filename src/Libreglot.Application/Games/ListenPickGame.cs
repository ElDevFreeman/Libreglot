using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;

namespace Libreglot.Application.Games;

/// <summary>The word is heard (never written) and its picture is picked among others.</summary>
public sealed class ListenPickGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<PictureQuestion>> CreateRoundAsync(PracticeFilter filter, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return PictureQuestions.Create(words, filter, count, randomizer);
    }
}
