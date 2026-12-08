namespace Libreglot.Application.Dictation;

/// <summary>
/// Word splitting and normalization shared by <see cref="DictationChecker"/> and <see cref="LiveFeedback"/>.
/// Case and quote style (straight or curly) are ignored; punctuation counts, except the period
/// that closes a sentence, which is optional. Abbreviations like "Mr." or "a.m." keep their periods.
/// </summary>
internal static class DictationText
{
    private static readonly HashSet<string> Abbreviations =
        ["mr", "mrs", "ms", "dr", "st", "jr", "sr", "prof", "vs", "mt", "ave", "etc", "mme", "mlle", "m"];

    private const string ClosingMarks = "\"')";

    public static char Fold(char c) => c switch
    {
        '\u2018' or '\u2019' or '\u02BC' => '\'',
        '\u201C' or '\u201D' or '\u00AB' or '\u00BB' => '"',
        _ => char.ToLowerInvariant(c)
    };

    public static string Normalize(string word) =>
        new(word.Where(c => !char.IsWhiteSpace(c)).Select(Fold).ToArray());

    /// <summary>Like <see cref="Normalize"/>, without punctuation; apostrophes stay, so "dont" is still not "don't".</summary>
    public static string NormalizeLetters(string word) =>
        new(Normalize(word).Where(c => c == '\'' || !(char.IsPunctuation(c) || char.IsSymbol(c))).ToArray());

    /// <summary>
    /// Splits on spaces. Loose punctuation ("Bonjour !") sticks to the word before it,
    /// so a space before a mark never counts as an extra word.
    /// </summary>
    public static List<string> Words(string? text)
    {
        var words = new List<string>();
        foreach (var token in (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (words.Count > 0 && !token.Any(char.IsLetterOrDigit))
                words[^1] += token;
            else
                words.Add(token);
        }
        return words;
    }

    /// <summary>Whether the word closes a sentence, so its final period may be left out (or added).</summary>
    public static bool EndsSentence(IReadOnlyList<string> words, int index)
    {
        var word = Normalize(words[index]).TrimEnd(ClosingMarks.ToCharArray());
        if (word.EndsWith('.'))
        {
            var core = word.TrimEnd('.').TrimStart('"', '\'', '(');
            if (core.Contains('.') || Abbreviations.Contains(core)) return false;
        }

        if (index == words.Count - 1) return true;
        if (!word.EndsWith('.')) return false;

        var next = words[index + 1].FirstOrDefault(char.IsLetterOrDigit);
        return char.IsUpper(next);
    }

    public static bool Matches(string expected, string typed, bool optionalPeriod) =>
        expected == typed || (optionalPeriod && TrimPeriod(expected) == TrimPeriod(typed));

    /// <summary>Removes the final period of a normalized word, even when closing quotes follow it ("tea." → "tea").</summary>
    public static string TrimPeriod(string word)
    {
        var end = word.Length;
        while (end > 0 && ClosingMarks.Contains(word[end - 1])) end--;
        return end > 0 && word[end - 1] == '.' ? word.Remove(end - 1, 1) : word;
    }
}
