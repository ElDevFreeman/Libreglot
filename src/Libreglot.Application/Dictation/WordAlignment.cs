namespace Libreglot.Application.Dictation;

/// <param name="Expected">Index of the expected word (null for an extra word).</param>
/// <param name="Actual">Index of the typed or spoken word (null for a missing word).</param>
internal readonly record struct AlignedWord(int? Expected, int? Actual, WordStatus Status);

/// <summary>
/// Levenshtein alignment over words, so a single missing word does not mark every following word as wrong.
/// Shared by <see cref="DictationChecker"/> (typed answers) and <see cref="Speaking.SpeakingChecker"/> (recognized speech).
/// </summary>
internal static class WordAlignment
{
    /// <param name="same">Whether expected word <c>i</c> matches actual word <c>j</c>.</param>
    public static List<AlignedWord> Align(int expectedCount, int actualCount, Func<int, int, bool> same)
    {
        int n = expectedCount, m = actualCount;
        var cost = new int[n + 1, m + 1];

        for (var i = 0; i <= n; i++) cost[i, 0] = i;
        for (var j = 0; j <= m; j++) cost[0, j] = j;

        for (var i = 1; i <= n; i++)
        for (var j = 1; j <= m; j++)
        {
            var substitution = same(i - 1, j - 1) ? 0 : 1;
            cost[i, j] = Math.Min(
                Math.Min(cost[i - 1, j] + 1, cost[i, j - 1] + 1),
                cost[i - 1, j - 1] + substitution);
        }

        var result = new List<AlignedWord>();
        int x = n, y = m;
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0)
            {
                var match = same(x - 1, y - 1);
                if (cost[x, y] == cost[x - 1, y - 1] + (match ? 0 : 1))
                {
                    result.Add(new AlignedWord(x - 1, y - 1, match ? WordStatus.Correct : WordStatus.Misspelled));
                    x--; y--;
                    continue;
                }
            }

            if (x > 0 && cost[x, y] == cost[x - 1, y] + 1)
            {
                result.Add(new AlignedWord(x - 1, null, WordStatus.Missing));
                x--;
            }
            else
            {
                result.Add(new AlignedWord(null, y - 1, WordStatus.Extra));
                y--;
            }
        }

        result.Reverse();
        return result;
    }

    /// <summary>Correct words over expected words, where every extra word also counts against the score.</summary>
    public static int Score(IReadOnlyList<WordResult> words)
    {
        var correct = words.Count(w => w.Status == WordStatus.Correct);
        var expected = words.Count(w => w.Status != WordStatus.Extra);
        var total = Math.Max(expected, 1) + words.Count(w => w.Status == WordStatus.Extra);
        return (int)Math.Round(correct * 100.0 / total);
    }
}
