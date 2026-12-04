using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public enum SpellingStatus
{
    Correct,
    Wrong,
    Missing,
    Extra
}

/// <summary>One position of the comparison: the expected letter and what was typed there (either may be missing).</summary>
public sealed record SpelledLetter(char? Expected, char? Typed, SpellingStatus Status);

public sealed record SpellingResult(bool IsCorrect, IReadOnlyList<SpelledLetter> Letters);

public sealed class SpellingBeeGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public const double SlowRate = 0.6;

    public async Task<IReadOnlyList<VocabularyWord>> CreateRoundAsync(PracticeFilter filter, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return randomizer.Shuffle(words.Where(w => filter.Matches(w.Level, w.Unit)).DistinctBy(w => w.Term.ToLowerInvariant()))
            .Take(count)
            .ToList();
    }

    /// <summary>The exact spelling, accents included; only case, surrounding spaces and the apostrophe style don't matter.</summary>
    public static SpellingResult Check(VocabularyWord word, string? answer)
    {
        var expected = Clean(word.Term);
        var typed = Clean(answer ?? "");
        return new SpellingResult(string.Equals(expected, typed, StringComparison.Ordinal), Diff(word.Term.Trim(), (answer ?? "").Trim()));
    }

    private static string Clean(string text) =>
        string.Join(' ', text.Replace('’', '\'').Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    /// <summary>Letter-by-letter alignment with the fewest edits (Levenshtein), comparing case-insensitively.</summary>
    public static IReadOnlyList<SpelledLetter> Diff(string expected, string typed)
    {
        var a = expected;
        var b = typed;
        var cost = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) cost[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) cost[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                cost[i, j] = Math.Min(
                    cost[i - 1, j - 1] + (Same(a[i - 1], b[j - 1]) ? 0 : 1),
                    Math.Min(cost[i - 1, j], cost[i, j - 1]) + 1);

        var letters = new List<SpelledLetter>();
        int x = a.Length, y = b.Length;
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0 && cost[x, y] == cost[x - 1, y - 1] + (Same(a[x - 1], b[y - 1]) ? 0 : 1))
            {
                var same = Same(a[x - 1], b[y - 1]);
                letters.Add(new SpelledLetter(a[x - 1], b[y - 1], same ? SpellingStatus.Correct : SpellingStatus.Wrong));
                x--; y--;
            }
            else if (x > 0 && cost[x, y] == cost[x - 1, y] + 1)
            {
                letters.Add(new SpelledLetter(a[x - 1], null, SpellingStatus.Missing));
                x--;
            }
            else
            {
                letters.Add(new SpelledLetter(null, b[y - 1], SpellingStatus.Extra));
                y--;
            }
        }

        letters.Reverse();
        return letters;
    }

    private static bool Same(char a, char b) =>
        char.ToLowerInvariant(a) == char.ToLowerInvariant(b) || (IsApostrophe(a) && IsApostrophe(b));

    private static bool IsApostrophe(char c) => c is '\'' or '’';
}
