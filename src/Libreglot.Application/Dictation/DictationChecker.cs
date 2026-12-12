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
/// except the period that closes a sentence (see <see cref="DictationText"/>), unless <c>ignorePunctuation</c>.
/// </summary>
public sealed class DictationChecker
{
    /// <param name="ignorePunctuation">Punctuation is optional (apostrophes still count: "dont" is not "don't").</param>
    public DictationResult Check(string expected, string typed, bool ignorePunctuation = false)
    {
        var expectedWords = DictationText.Words(expected);
        var typedWords = DictationText.Words(typed);

        Func<string, string> normalize = ignorePunctuation ? DictationText.NormalizeLetters : DictationText.Normalize;
        var expectedNorm = expectedWords.Select(normalize).ToList();
        var typedNorm = typedWords.Select(normalize).ToList();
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

    /// <summary>
    /// Answer typed word by word, one slot per expected word (see <see cref="DictationService.Words"/>): each slot is
    /// compared with its own word, punctuation optional; an empty slot is a missing word, extra slots extra words.
    /// </summary>
    public DictationResult CheckSlots(string expected, IReadOnlyList<string> slots)
    {
        var expectedWords = DictationText.Words(expected);
        var words = new List<WordResult>();
        for (var i = 0; i < Math.Max(expectedWords.Count, slots.Count); i++)
        {
            var typed = i < slots.Count ? slots[i].Trim() : "";
            if (i >= expectedWords.Count)
            {
                if (typed.Length > 0) words.Add(new WordResult(null, typed, WordStatus.Extra));
                continue;
            }

            var word = expectedWords[i];
            var status = typed.Length == 0 ? WordStatus.Missing
                : DictationText.NormalizeLetters(word) == DictationText.NormalizeLetters(typed) ? WordStatus.Correct
                : WordStatus.Misspelled;
            words.Add(new WordResult(word, typed.Length == 0 ? null : typed, status));
        }

        return new DictationResult(words, WordAlignment.Score(words));
    }
}
