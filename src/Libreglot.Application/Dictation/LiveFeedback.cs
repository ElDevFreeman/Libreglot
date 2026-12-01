namespace Libreglot.Application.Dictation;

public enum CharStatus
{
    /// <summary>Spaces and punctuation: they don't count while typing.</summary>
    Neutral,
    Correct,
    Wrong
}

public sealed record TypedChar(char Value, CharStatus Status);

/// <summary>
/// Letter-by-letter feedback while the learner types. Each typed word is compared with the
/// expected word in the same position, ignoring case, punctuation and apostrophe style
/// (like <see cref="DictationChecker"/>), so a half-typed word is never marked wrong.
/// </summary>
public static class LiveFeedback
{
    public static IReadOnlyList<TypedChar> Compare(string expected, string? typed)
    {
        var expectedWords = (expected ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(Letters)
            .Where(w => w.Length > 0)
            .ToList();

        var result = new List<TypedChar>((typed ?? string.Empty).Length);
        var wordIndex = -1;
        var letterIndex = 0;
        var inWord = false;

        foreach (var c in typed ?? string.Empty)
        {
            if (char.IsWhiteSpace(c))
            {
                inWord = false;
                result.Add(new TypedChar(c, CharStatus.Neutral));
                continue;
            }

            var letter = Fold(c);
            if (!IsLetter(letter))
            {
                result.Add(new TypedChar(c, CharStatus.Neutral));
                continue;
            }

            if (!inWord)
            {
                inWord = true;
                wordIndex++;
                letterIndex = 0;
            }

            var target = wordIndex < expectedWords.Count ? expectedWords[wordIndex] : "";
            var ok = letterIndex < target.Length && target[letterIndex] == letter;
            result.Add(new TypedChar(c, ok ? CharStatus.Correct : CharStatus.Wrong));
            letterIndex++;
        }

        return result;
    }

    private static string Letters(string word) =>
        new(word.Select(Fold).Where(IsLetter).ToArray());

    private static char Fold(char c) => c == '\u2019' ? '\'' : char.ToLowerInvariant(c);

    private static bool IsLetter(char c) => char.IsLetterOrDigit(c) || c == '\'';
}
