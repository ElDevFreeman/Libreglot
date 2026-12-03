namespace Libreglot.Application.Dictation;

public enum CharStatus
{
    /// <summary>Spaces: they don't count while typing.</summary>
    Neutral,
    Correct,
    Wrong
}

public sealed record TypedChar(char Value, CharStatus Status);

/// <summary>
/// Letter-by-letter feedback while the learner types. Each typed word is compared with the
/// expected word in the same position, punctuation included but ignoring case and quote style
/// (like <see cref="DictationChecker"/>), so a half-typed word is never marked wrong.
/// The period that closes a sentence is optional.
/// </summary>
public static class LiveFeedback
{
    public static IReadOnlyList<TypedChar> Compare(string expected, string? typed)
    {
        typed ??= string.Empty;
        var expectedWords = DictationText.Words(expected);
        var expectedNorm = expectedWords.Select(DictationText.Normalize).ToList();

        var statuses = new CharStatus[typed.Length];
        var typedWords = SplitWords(typed);

        for (var w = 0; w < typedWords.Count; w++)
        {
            var positions = typedWords[w];
            var word = new string(positions.Select(p => DictationText.Fold(typed[p])).ToArray());
            var target = w < expectedNorm.Count ? expectedNorm[w] : "";
            var allRight = false;

            if (target.Length > 0 && !target.StartsWith(word, StringComparison.Ordinal) && DictationText.EndsSentence(expectedWords, w))
            {
                var trimmed = DictationText.TrimPeriod(target);
                if (trimmed.StartsWith(word, StringComparison.Ordinal)) target = trimmed;
                else allRight = DictationText.Matches(target, word, optionalPeriod: true);
            }

            for (var i = 0; i < positions.Count; i++)
                statuses[positions[i]] = allRight || (i < target.Length && target[i] == word[i]) ? CharStatus.Correct : CharStatus.Wrong;
        }

        return typed.Select((c, i) => new TypedChar(c, char.IsWhiteSpace(c) ? CharStatus.Neutral : statuses[i])).ToList();
    }

    /// <summary>Positions of the characters of each typed word, grouped like <see cref="DictationText.Words"/>.</summary>
    private static List<List<int>> SplitWords(string typed)
    {
        var words = new List<List<int>>();
        var i = 0;
        while (i < typed.Length)
        {
            if (char.IsWhiteSpace(typed[i])) { i++; continue; }

            var token = new List<int>();
            var hasLetters = false;
            for (; i < typed.Length && !char.IsWhiteSpace(typed[i]); i++)
            {
                token.Add(i);
                hasLetters |= char.IsLetterOrDigit(typed[i]);
            }

            if (words.Count > 0 && !hasLetters)
                words[^1].AddRange(token);
            else
                words.Add(token);
        }
        return words;
    }
}
