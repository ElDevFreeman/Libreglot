using Libreglot.Application.Dictation;

namespace Libreglot.Application.Speaking;

/// <param name="Words">Each word of the phrase, with what the recognizer heard in <see cref="WordResult.Typed"/>.</param>
/// <param name="Heard">The transcription that was scored (the best of the alternatives).</param>
public sealed record SpeakingResult(IReadOnlyList<WordResult> Words, int Score, string Heard)
{
    public bool IsPerfect => Score == 100;
}

/// <summary>
/// Compares what the speech recognizer heard against the phrase the learner read aloud.
/// Unlike <see cref="DictationChecker"/>, writing doesn't count: punctuation, case and accents are ignored, numbers match
/// their words ("15" = "fifteen") and homophones match each other ("two" = "too"), since they sound the same.
/// A word the recognizer didn't understand most likely wasn't pronounced clearly.
/// </summary>
public sealed class SpeakingChecker
{
    /// <param name="heard">Alternative transcriptions from the recognizer; the one closest to the phrase is scored.</param>
    /// <param name="language">ISO 639-1 code (or BCP 47 locale) of the phrase's language, for numbers and homophones.</param>
    public SpeakingResult Check(string expected, IReadOnlyList<string> heard, string language)
    {
        var lang = language.Split('-')[0].ToLowerInvariant();
        IEnumerable<string> alternatives = heard.Count == 0 ? [""] : heard;
        return alternatives.Select(h => Check(expected, h, lang)).MaxBy(r => r.Score)!;
    }

    private static SpeakingResult Check(string expected, string heard, string lang)
    {
        var expectedWords = DictationText.Words(expected);
        var heardWords = DictationText.Words(heard);
        var expectedTokens = SpokenText.Tokens(expectedWords, lang);
        var heardTokens = SpokenText.Tokens(heardWords, lang);

        var aligned = WordAlignment.Align(expectedTokens.Count, heardTokens.Count,
            (i, j) => expectedTokens[i].Sound == heardTokens[j].Sound);

        var words = Group(aligned, expectedTokens, heardTokens, expectedWords, heardWords);
        return new SpeakingResult(words, WordAlignment.Score(words), heard.Trim());
    }

    /// <summary>
    /// Turns the alignment of spoken tokens back into written words: "382" is four tokens
    /// ("three hundred eighty two") and counts as correct only when all of them were heard.
    /// </summary>
    private static List<WordResult> Group(List<AlignedWord> aligned, List<SpokenToken> expectedTokens, List<SpokenToken> heardTokens,
        List<string> expectedWords, List<string> heardWords)
    {
        var result = new List<(int? Index, WordResult Word)>();
        int? current = null;
        var statuses = new List<WordStatus>();
        var heardIn = new List<int>();
        int? lastExtra = null;

        void Flush()
        {
            if (current is not { } index) return;
            var status = statuses.All(s => s == WordStatus.Correct) ? WordStatus.Correct
                : statuses.All(s => s == WordStatus.Missing) ? WordStatus.Missing
                : WordStatus.Misspelled;
            var typed = heardIn.Count == 0 ? null : string.Join(' ', heardIn.Distinct().Select(i => heardWords[i]));
            result.Add((index, new WordResult(expectedWords[index], typed, status)));
            current = null;
            statuses.Clear();
            heardIn.Clear();
        }

        foreach (var token in aligned)
        {
            if (token.Expected is not { } e)
            {
                var source = heardTokens[token.Actual!.Value].Word;
                if (current is not null && heardIn.Contains(source))
                {
                    // The rest of a heard word that was already compared ("21" heard for "twenty"): it doesn't match.
                    statuses.Add(WordStatus.Misspelled);
                    continue;
                }
                Flush();
                if (source != lastExtra) result.Add((null, new WordResult(null, heardWords[source], WordStatus.Extra)));
                lastExtra = source;
                continue;
            }

            lastExtra = null;
            var word = expectedTokens[e].Word;
            if (word != current)
            {
                Flush();
                current = word;
            }
            statuses.Add(token.Status);
            if (token.Actual is { } a) heardIn.Add(heardTokens[a].Word);
        }
        Flush();

        // A word with nothing to pronounce (a lone "—") counts as said.
        var spoken = expectedTokens.Select(t => t.Word).ToHashSet();
        for (var i = 0; i < expectedWords.Count; i++)
        {
            if (spoken.Contains(i)) continue;
            var at = result.FindIndex(r => r.Index > i);
            var silent = ((int?)i, new WordResult(expectedWords[i], null, WordStatus.Correct));
            if (at < 0) result.Add(silent); else result.Insert(at, silent);
        }

        return result.Select(r => r.Word).ToList();
    }
}
