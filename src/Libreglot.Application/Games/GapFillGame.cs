using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <summary>"I am from Mexico." as Before "I ", Answer "am", After " from Mexico.", with <see cref="Options"/> to choose from.</summary>
public sealed record GapQuestion(SentenceExercise Exercise, string Before, string Answer, string After, IReadOnlyList<string> Options);

public sealed partial class GapFillGame(ISentenceRepository repository, CourseService courses, IRandomizer randomizer)
{
    public const int OptionCount = 4;

    // Words of the course's language that are easily confused with each other: the best distractors.
    private static readonly Dictionary<string, string[][]> GrammarSets = new()
    {
        ["en"] =
        [
            ["am", "is", "are", "was", "were", "be"],
            ["do", "does", "did", "don't", "doesn't", "didn't"],
            ["have", "has", "had"],
            ["a", "an", "the", "some"],
            ["in", "on", "at", "to", "from", "for", "with", "of", "by"],
            ["he", "she", "it", "they", "we", "you", "i"],
            ["him", "her", "them", "us", "me"],
            ["my", "your", "his", "her", "our", "their", "its"],
            ["this", "that", "these", "those"],
            ["can", "can't", "will", "would", "should", "must"],
            ["and", "but", "or", "because", "so"],
            ["where", "when", "what", "who", "why", "how", "which"]
        ],
        ["fr"] =
        [
            ["le", "la", "les", "l'"],
            ["un", "une", "des", "du", "de", "d'"],
            ["est", "sont", "es", "suis", "êtes", "sommes"],
            ["ai", "as", "a", "avons", "avez", "ont"],
            ["à", "au", "aux", "en", "dans", "chez", "sur", "avec", "pour"],
            ["je", "tu", "il", "elle", "nous", "vous", "ils", "elles", "on"],
            ["mon", "ma", "mes", "ton", "ta", "tes", "son", "sa", "ses", "notre", "votre", "leur"],
            ["ce", "cet", "cette", "ces"],
            ["et", "mais", "ou", "donc", "car"],
            ["où", "quand", "comment", "pourquoi", "quel", "quelle", "qui", "que"]
        ]
    };

    public async Task<IReadOnlyList<GapQuestion>> CreateRoundAsync(PracticeFilter filter, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var all = await repository.GetByLevelAsync(course.Id, null, ct);
        var pool = all.Where(e => filter.Matches(e.Level, e.Unit)).ToList();
        var sets = GrammarSets.GetValueOrDefault(course.Target.Code, []);
        var vocabulary = all.SelectMany(e => Tokens(e.Sentence).Where(t => t.Index == 0 || !IsName(t.Word)))
            .Select(t => t.Word.ToLowerInvariant())
            .Where(w => w.Length >= 3 && !w.Any(char.IsDigit)).Distinct().ToList();

        return randomizer.Shuffle(pool)
            .Select(e => CreateQuestion(e, vocabulary, sets))
            .OfType<GapQuestion>()
            .Take(count)
            .ToList();
    }

    /// <summary>Blanks a grammar word when there is one (half of the time when there are content words too), else a content word.</summary>
    public GapQuestion? CreateQuestion(SentenceExercise exercise, IReadOnlyList<string> vocabulary, string language) =>
        CreateQuestion(exercise, vocabulary, GrammarSets.GetValueOrDefault(language, []));

    private GapQuestion? CreateQuestion(SentenceExercise exercise, IReadOnlyList<string> vocabulary, string[][] sets)
    {
        string[]? SetOf(string word) => sets.FirstOrDefault(s => s.Contains(word, StringComparer.OrdinalIgnoreCase));

        var tokens = Tokens(exercise.Sentence).ToList();
        var grammar = tokens.Where(t => SetOf(t.Word) is not null).ToList();
        var content = tokens.Where(t => SetOf(t.Word) is null && t.Word.Length >= 3 && !t.Word.Any(char.IsDigit)
            && (t.Index == 0 || !IsName(t.Word))).ToList();

        var candidates = grammar.Count > 0 && (content.Count == 0 || randomizer.Next(2) == 0) ? grammar : content;
        if (candidates.Count == 0) return null;
        var gap = candidates[randomizer.Next(candidates.Count)];

        var distractors = Distractors(gap.Word, SetOf(gap.Word), vocabulary.Where(v => SetOf(v) is null), exercise.Sentence).Select(d => gap.Index == 0 ? Capitalize(d) : d).ToList();
        if (distractors.Count < OptionCount - 1) return null;

        var options = randomizer.Shuffle(distractors.Take(OptionCount - 1).Append(gap.Word));
        return new GapQuestion(exercise, exercise.Sentence[..gap.Index], gap.Word, exercise.Sentence[(gap.Index + gap.Word.Length)..], options);
    }

    public static bool Check(GapQuestion question, string option) =>
        string.Equals(question.Answer, option, StringComparison.OrdinalIgnoreCase);

    private List<string> Distractors(string word, string[]? set, IEnumerable<string> vocabulary, string sentence)
    {
        var picked = new List<string>();
        if (set is not null)
            picked.AddRange(randomizer.Shuffle(set.Where(w => !w.Equals(word, StringComparison.OrdinalIgnoreCase)))
                .Select(w => w == "i" ? "I" : w));

        // Other words of the course, preferring ones of a similar length; never a word that would also fit here.
        var others = randomizer.Shuffle(vocabulary.Where(v => !sentence.Contains(v, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(v => Math.Abs(v.Length - word.Length) / 3);
        picked.AddRange(others);

        return picked.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(w => !w.Equals(word, StringComparison.OrdinalIgnoreCase))
            .Take(OptionCount - 1)
            .ToList();
    }


    private static bool IsName(string word) => char.IsUpper(word[0]) && word != "I";

    private static string Capitalize(string word) => char.ToUpperInvariant(word[0]) + word[1..];

    /// <summary>Words without the punctuation around them; elided articles keep their apostrophe ("l'" of "l'appartement").</summary>
    private static IEnumerable<(int Index, string Word)> Tokens(string sentence) =>
        WordRegex().Matches(sentence).Select(m => (m.Index, m.Value));

    [GeneratedRegex(@"\b[lLdDjJ]'|[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*")]
    private static partial Regex WordRegex();
}
