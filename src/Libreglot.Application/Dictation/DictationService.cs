using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Dictation;

/// <summary>A phrase to transcribe, with the initials hint shown from the start.</summary>
/// <param name="FromSentences">
/// Comes from sentences.json rather than dictation.json: no character of its own, so it is heard with one of the
/// course's voices (<see cref="Audio.CourseAudio.SentenceSpeaker"/>).
/// </param>
public sealed record DictationItem(DictationPhrase Phrase, string Hint, bool FromSentences);

/// <summary>A word of the grammar breakdown, labelled in Spanish (see <see cref="GrammarLabels"/>).</summary>
/// <param name="Ipa">IPA pronunciation without slashes, or <c>null</c> when unknown.</param>
/// <param name="Role">Role in the sentence (Sujeto, Objeto directo…), or <c>null</c> when it has none worth naming.</param>
public sealed record GrammarWord(string Text, string? Ipa, string PartOfSpeech, string? Role);

/// <summary>A part of the sentence (Sujeto, Verbo, Frase preposicional…) and its words; <c>null</c> label for words outside any part.</summary>
public sealed record GrammarPart(string? Label, IReadOnlyList<GrammarWord> Words);

public sealed class DictationService(
    IDictationRepository repository,
    ISentenceRepository sentences,
    IGrammarRepository grammar,
    CourseService courses,
    IRandomizer randomizer,
    DictationChecker checker)
{
    /// <summary>
    /// Phrases of dictation.json and sentences of sentences.json (no speaker: their audio uses a rotating voice, see
    /// <see cref="Audio.CourseAudio.ForDictation"/>), filtered, without repeating a text.
    /// </summary>
    public async Task<IReadOnlyList<DictationItem>> CreateSessionAsync(PracticeFilter filter, int count = 5, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var phrases = (await repository.GetByLevelAsync(course.Id, filter.Level, ct))
            .Where(p => filter.Matches(p.Level, p.Unit))
            .Select(p => new DictationItem(p, BuildHint(p), FromSentences: false));
        var fromSentences = (await sentences.GetByLevelAsync(course.Id, filter.Level, ct))
            .Where(s => filter.Matches(s.Level, s.Unit))
            .Select(s => new DictationPhrase(s.Sentence, s.Translation, "", s.Level, speaker: null, s.Unit))
            .Select(p => new DictationItem(p, BuildHint(p), FromSentences: true));

        var pool = phrases.Concat(fromSentences).DistinctBy(i => SentenceGrammar.KeyOf(i.Phrase.Text));
        return randomizer.Shuffle(pool).Take(count).ToList();
    }

    public DictationResult Check(DictationPhrase phrase, string typed) => checker.Check(phrase.Text, typed);

    /// <summary>Answer typed one slot per word (<see cref="Words"/>); punctuation is optional.</summary>
    public DictationResult CheckSlots(DictationPhrase phrase, IReadOnlyList<string> slots) => checker.CheckSlots(phrase.Text, slots);

    /// <summary>The words to type, one answer slot each (punctuation sticks to its word: "Hello," "there!").</summary>
    public static IReadOnlyList<string> Words(DictationPhrase phrase) => DictationText.Words(phrase.Text);

    /// <summary>
    /// Hint for the word being typed: keeps what is right so far (case and quote style ignored) and reveals the next
    /// letter of the word, written as in the phrase; the whole word once it is complete.
    /// </summary>
    public static string RevealNextLetter(string word, string typed)
    {
        var right = 0;
        while (right < word.Length && right < typed.Length && DictationText.Fold(word[right]) == DictationText.Fold(typed[right])) right++;
        return word[..Math.Min(word.Length, right + 1)];
    }

    /// <summary>
    /// Whether the slot holds the whole word, compared like <see cref="CheckSlots"/> (case, quote style and punctuation
    /// ignored), so the slot can be locked as solved. An empty slot is never complete.
    /// </summary>
    public static bool IsWordComplete(string word, string? typed) =>
        !string.IsNullOrWhiteSpace(typed) && DictationText.NormalizeLetters(word) == DictationText.NormalizeLetters(typed.Trim());

    /// <summary>
    /// The first slot from <paramref name="from"/> on that is not locked, wrapping around to the earlier ones;
    /// <c>null</c> when every slot is locked.
    /// </summary>
    public static int? NextOpenSlot(IReadOnlyList<bool> locked, int from)
    {
        for (var i = Math.Max(0, from); i < locked.Count; i++)
            if (!locked[i]) return i;
        for (var i = 0; i < Math.Min(from, locked.Count); i++)
            if (!locked[i]) return i;
        return null;
    }

    /// <summary>First letter (or digit) of each word, as shown above the slots: "The brain is in the head." → T b i i t h.</summary>
    public static IReadOnlyList<string> Initials(DictationPhrase phrase) =>
        Words(phrase).Select(w => w.FirstOrDefault(char.IsLetterOrDigit) is var c and not default(char) ? c.ToString() : w[..1]).ToList();

    /// <summary>
    /// The sentence split into its parts (Sujeto, Verbo, Frase preposicional…), each word with its IPA, part of speech and
    /// role; words outside any part form unlabelled parts. Punctuation is left out. Empty when the sentence isn't annotated.
    /// </summary>
    public async Task<IReadOnlyList<GrammarPart>> GetGrammarAsync(string text, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var sentence = await grammar.FindAsync(course.Id, text, ct);
        if (sentence is null) return [];

        var groupOf = new GrammarGroup?[sentence.Tokens.Count];
        foreach (var group in sentence.Groups)
            for (var i = group.Start; i < group.End && i < groupOf.Length; i++)
                groupOf[i] ??= group;

        var parts = new List<(GrammarGroup? Group, List<GrammarWord> Words)>();
        for (var i = 0; i < sentence.Tokens.Count; i++)
        {
            var token = sentence.Tokens[i];
            if (GrammarLabels.IsPunctuation(token.Pos)) continue;
            var word = new GrammarWord(token.Text, token.Ipa, GrammarLabels.PartOfSpeech(token.Pos, token.Text), GrammarLabels.Role(token.Dep));
            if (parts.Count > 0 && ReferenceEquals(parts[^1].Group, groupOf[i]))
                parts[^1].Words.Add(word);
            else
                parts.Add((groupOf[i], [word]));
        }

        return parts.Select(p => new GrammarPart(p.Group is { } g ? GrammarLabels.Group(g.Role) : null, p.Words)).ToList();
    }

    /// <summary>Hint showing the first letter of each word: "I'm going home" → "I__ g____ h___".</summary>
    public static string BuildHint(DictationPhrase phrase) =>
        string.Join(' ', phrase.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w[0] + new string(w.Skip(1).Select(c => char.IsLetter(c) ? '_' : c).ToArray())));
}
