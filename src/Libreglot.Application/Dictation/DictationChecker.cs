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
/// mark every following word as wrong. Case and quote style are ignored; punctuation counts,
/// except the period that closes a sentence (see <see cref="DictationText"/>).
/// </summary>
public sealed class DictationChecker
{
    public DictationResult Check(string expected, string typed)
    {
        var expectedWords = DictationText.Words(expected);
        var typedWords = DictationText.Words(typed);

        var expectedNorm = expectedWords.Select(DictationText.Normalize).ToList();
        var typedNorm = typedWords.Select(DictationText.Normalize).ToList();
        var optional = Enumerable.Range(0, expectedWords.Count).Select(i => DictationText.EndsSentence(expectedWords, i)).ToList();

        var words = WordAlignment.Align(expectedWords.Count, typedWords.Count,
                (i, j) => DictationText.Matches(expectedNorm[i], typedNorm[j], optional[i]))
            .Select(w => new WordResult(
                w.Expected is { } e ? expectedWords[e] : null,
                w.Actual is { } a ? typedWords[a] : null,
                w.Status))
            .ToList();

        return new DictationResult(words, WordAlignment.Score(words));
    }
}
