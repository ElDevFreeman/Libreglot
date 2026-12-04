using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Speaking;

/// <summary>Pronunciation practice: the learner reads the dictation phrases aloud.</summary>
public sealed class SpeakingService(IDictationRepository repository, CourseService courses, IRandomizer randomizer, SpeakingChecker checker)
{
    public async Task<IReadOnlyList<DictationPhrase>> CreateSessionAsync(PracticeFilter filter, int count = 5, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var phrases = await repository.GetByLevelAsync(course.Id, filter.Level, ct);
        return randomizer.Shuffle(phrases.Where(p => filter.Matches(p.Level, p.Unit))).Take(count).ToList();
    }

    public SpeakingResult Check(DictationPhrase phrase, IReadOnlyList<string> heard, string language) =>
        checker.Check(phrase.Text, heard, language);
}
