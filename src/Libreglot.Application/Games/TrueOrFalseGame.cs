using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <summary>The picture of <paramref name="Word"/> shown with the term of <paramref name="Shown"/>.</summary>
public sealed record TrueOrFalseStatement(VocabularyWord Word, VocabularyWord Shown)
{
    public bool IsTrue => ReferenceEquals(Word, Shown);
}

public sealed class TrueOrFalseGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    /// <summary>About half the statements pair the picture with another word (from the same topic and level when possible).</summary>
    public async Task<IReadOnlyList<TrueOrFalseStatement>> CreateRoundAsync(PracticeFilter filter, int count = 15, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var pool = await repository.GetAllAsync(course.Id, ct);

        return PictureQuestions.Create(pool, filter, count, randomizer)
            .Select(q => q.Word)
            .Select(w => new TrueOrFalseStatement(w,
                randomizer.Next(2) == 1 && PictureQuestions.Distractor(w, pool, randomizer) is { } other ? other : w))
            .ToList();
    }

    public static bool Check(TrueOrFalseStatement statement, bool answer) => statement.IsTrue == answer;
}
