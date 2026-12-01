using System.Globalization;
using System.Text;

namespace Libreglot.Application.Dictation;

public enum WordStatus
{
    Correct,
    Misspelled,
    Missing,
    Extra
}

/// <param name="Expected">Word from the original phrase (null when the learner typed an extra word).</param>
/// <param name="Typed">Word the learner typed (null when the word was missing).</param>
public sealed record WordResult(string? Expected, string? Typed, WordStatus Status);

public sealed record DictationResult(IReadOnlyList<WordResult> Words, int Score)
{
    public bool IsPerfect => Score == 100;
}

/// <summary>
/// Compares what the learner typed against the expected phrase, word by word.
/// Uses a Levenshtein alignment over words, so a single missing word does not
/// mark every following word as wrong. Case, punctuation and apostrophe style are ignored.
/// </summary>
public sealed class DictationChecker
{
    public DictationResult Check(string expected, string typed)
    {
        var expectedWords = Tokenize(expected);
        var typedWords = Tokenize(typed);

        var words = Align(expectedWords, typedWords);

        var correct = words.Count(w => w.Status == WordStatus.Correct);
        var total = Math.Max(expectedWords.Count, 1) + words.Count(w => w.Status == WordStatus.Extra);
        var score = (int)Math.Round(correct * 100.0 / total);

        return new DictationResult(words, score);
    }

    private static List<WordResult> Align(IReadOnlyList<string> expected, IReadOnlyList<string> typed)
    {
        int n = expected.Count, m = typed.Count;
        var cost = new int[n + 1, m + 1];

        for (var i = 0; i <= n; i++) cost[i, 0] = i;
        for (var j = 0; j <= m; j++) cost[0, j] = j;

        for (var i = 1; i <= n; i++)
        for (var j = 1; j <= m; j++)
        {
            var substitution = Normalize(expected[i - 1]) == Normalize(typed[j - 1]) ? 0 : 1;
            cost[i, j] = Math.Min(
                Math.Min(cost[i - 1, j] + 1, cost[i, j - 1] + 1),
                cost[i - 1, j - 1] + substitution);
        }

        var result = new List<WordResult>();
        int x = n, y = m;
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0)
            {
                var same = Normalize(expected[x - 1]) == Normalize(typed[y - 1]);
                if (cost[x, y] == cost[x - 1, y - 1] + (same ? 0 : 1))
                {
                    result.Add(new WordResult(expected[x - 1], typed[y - 1], same ? WordStatus.Correct : WordStatus.Misspelled));
                    x--; y--;
                    continue;
                }
            }

            if (x > 0 && cost[x, y] == cost[x - 1, y] + 1)
            {
                result.Add(new WordResult(expected[x - 1], null, WordStatus.Missing));
                x--;
            }
            else
            {
                result.Add(new WordResult(null, typed[y - 1], WordStatus.Extra));
                y--;
            }
        }

        result.Reverse();
        return result;
    }

    private static List<string> Tokenize(string? text) =>
        (text ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => Normalize(w).Length > 0)
            .ToList();

    private static string Normalize(string word)
    {
        var sb = new StringBuilder(word.Length);
        foreach (var c in word.Replace('’', '\'').ToLower(CultureInfo.InvariantCulture))
        {
            if (char.IsLetterOrDigit(c) || c == '\'')
                sb.Append(c);
        }
        return sb.ToString();
    }
}
