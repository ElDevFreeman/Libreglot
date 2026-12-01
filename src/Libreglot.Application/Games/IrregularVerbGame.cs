using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Games;

public sealed record VerbAnswerResult(bool PastSimpleCorrect, bool PastParticipleCorrect)
{
    public bool IsCorrect => PastSimpleCorrect && PastParticipleCorrect;
}

public sealed class IrregularVerbGame(IIrregularVerbRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<IrregularVerb>> CreateRoundAsync(CefrLevel? maxLevel, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var verbs = await repository.GetAllAsync(course.Id, ct);
        var pool = maxLevel is null ? verbs : verbs.Where(v => v.Level <= maxLevel).ToList();
        return randomizer.Shuffle(pool).Take(count).ToList();
    }

    public static VerbAnswerResult Check(IrregularVerb verb, string pastSimple, string pastParticiple) =>
        new(verb.IsCorrectPastSimple(pastSimple), verb.IsCorrectPastParticiple(pastParticiple));
}
