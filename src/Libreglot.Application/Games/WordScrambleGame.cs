using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public sealed record ScrambledWord(VocabularyWord Word, IReadOnlyList<char> Letters);

public sealed class WordScrambleGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<ScrambledWord>> CreateRoundAsync(PracticeFilter filter, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return randomizer.Shuffle(words.Where(w => filter.Matches(w.Level, w.Unit)))
            .Take(count)
            .Select(w => new ScrambledWord(w, Scramble(w.Term)))
            .ToList();
    }

    public static bool Check(VocabularyWord word, string answer) =>
        string.Equals(word.Term.Trim(), answer?.Trim(), StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<char> Scramble(string term)
    {
        var letters = term.ToUpperInvariant().ToCharArray();
        if (letters.Distinct().Count() < 2) return letters;

        IReadOnlyList<char> shuffled;
        do shuffled = randomizer.Shuffle(letters);
        while (shuffled.SequenceEqual(letters));

        return shuffled;
    }
}
