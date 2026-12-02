using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Dictation;

public sealed class DictationService(IDictationRepository repository, CourseService courses, IRandomizer randomizer, DictationChecker checker)
{
    public async Task<IReadOnlyList<DictationPhrase>> CreateSessionAsync(PracticeFilter filter, int count = 5, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var phrases = await repository.GetByLevelAsync(course.Id, filter.Level, ct);
        return randomizer.Shuffle(phrases.Where(p => filter.Matches(p.Level, p.Unit))).Take(count).ToList();
    }

    public DictationResult Check(DictationPhrase phrase, string typed) => checker.Check(phrase.Text, typed);

    /// <summary>Hint showing the first letter of each word: "I'm going home" → "I__ g____ h___".</summary>
    public static string BuildHint(DictationPhrase phrase) =>
        string.Join(' ', phrase.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w[0] + new string(w.Skip(1).Select(c => char.IsLetter(c) ? '_' : c).ToArray())));
}
