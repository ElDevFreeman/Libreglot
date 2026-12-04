using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Lessons;

/// <param name="Image">Path of the picture in wwwroot/img/words, without extension.</param>
/// <param name="Word">The course's vocabulary word for the term, when the picture is that word's (so it can go to the review queue).</param>
public sealed record LessonPicture(string Image, VocabularyWord? Word = null);

/// <summary>
/// Finds a picture for each row of a lesson's vocabulary and phrase tables. In order: the course's own list
/// (lesson-pictures.json), a word of the course's vocabulary with the same term, a word of any course with the same
/// translation, and, for single words, a vocabulary word the row contains.
/// </summary>
public sealed partial class LessonPictures
{
    // Words too vague to stand for a whole row ("right now", "all day", "after that").
    private static readonly HashSet<string> Vague = new string[]
    {
        "right", "left", "all", "now", "after", "before", "past", "same", "first", "last", "line", "number", "check",
        "next", "back", "over", "time", "well", "good", "very", "much", "many", "more", "most", "some", "thing",
        "things", "make", "take", "have", "need", "want", "like", "just", "only", "still", "ago", "sure", "position",
        "trendy", "light", "kind", "part", "point", "place", "about", "down", "off", "out", "away", "here", "there",
        "chose", "faire", "avoir", "être", "aller", "tout", "bien", "plus", "fois", "temps", "jour", "année", "heure",
        "bon", "bonne", "mettre", "prendre", "quelque", "peu", "très", "comme", "même", "autre", "après", "avant",
        "marron", "gare", "carré", "ligne", "numéro", "fin", "dernier", "premier", "moins", "assez", "trop", "encore",
        "todo", "toda", "cosa", "algo", "vez", "bien", "más", "menos", "hora", "tiempo", "parte", "lugar", "hacer",
        "tener", "poner", "estar", "ser", "llevar", "dar", "ahora", "mismo", "misma", "otro", "otra", "último", "primero",
        "línea", "número", "cuadrado", "estación", "seguro", "posición", "moda", "hace", "pasado", "derecha", "izquierda",
    }.Select(Normalize).ToHashSet();

    private readonly IReadOnlyDictionary<string, string> _curated;
    private readonly Dictionary<string, VocabularyWord> _byTerm = new();
    private readonly Dictionary<string, VocabularyWord> _byTranslation = new();

    /// <param name="curated">Pictures chosen by hand, by the term exactly as the lesson's table writes it (without
    /// Markdown formatting). They win over everything else.</param>
    /// <param name="course">Vocabulary of the lesson's course.</param>
    /// <param name="others">Vocabulary of the other courses with the same native language, matched by translation only.</param>
    public LessonPictures(IReadOnlyDictionary<string, string> curated, IEnumerable<VocabularyWord> course, IEnumerable<VocabularyWord> others)
    {
        _curated = curated;
        var own = course.Where(w => w.HasPicture).OrderByDescending(w => w.IsExactPicture).ToList();
        foreach (var word in own)
            foreach (var key in Keys(word.Term))
                _byTerm.TryAdd(key, word);
        var all = own.Concat(others.Where(w => w.HasPicture)).Where(w => w.IsExactPicture);
        foreach (var word in all)
            foreach (var key in Keys(word.Translation))
                _byTranslation.TryAdd(key, word);
    }

    public LessonPicture? Find(LessonPhrase phrase)
    {
        var terms = Keys(phrase.Term).ToList();
        var word = terms.Select(k => _byTerm.GetValueOrDefault(k)).FirstOrDefault(w => w is not null);
        if (_curated.TryGetValue(phrase.Term, out var image)) return new LessonPicture(image, word);
        if (word is not null) return new LessonPicture(word.Image!, word);

        if (Keys(phrase.Translation).Select(k => _byTranslation.GetValueOrDefault(k)).FirstOrDefault(w => w is not null) is { } same)
            return new LessonPicture(same.Image!);

        // "a cup of coffee" → coffee: only the course's words that the picture shows, and not the vague ones.
        var padded = $" {string.Join(' ', terms)} ";
        var inside = _byTerm
            .Where(kv => kv.Key.Length >= 4 && kv.Value.IsExactPicture && !Vague.Contains(kv.Key) && padded.Contains($" {kv.Key} "))
            .OrderByDescending(kv => kv.Key.Length)
            .Select(kv => kv.Value)
            .FirstOrDefault();
        return inside is null ? null : new LessonPicture(inside.Image!);
    }

    /// <summary>"**the** apple (fruit) / apples" → ["apple", "apples"]: no formatting, notes, articles or accents.</summary>
    internal static IEnumerable<string> Keys(string text) =>
        text.Split([" / ", " — ", " – ", " - ", ",", ";", "/"], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize)
            .Where(k => k.Length >= 2)
            .Distinct();

    private static string Normalize(string text)
    {
        var s = text.Replace("*", "").Replace('’', '\'');
        s = ParenRegex().Replace(s, " ").Trim().ToLowerInvariant();
        s = ArticleRegex().Replace(s, "");
        s = s.Trim(' ', '.', '!', '?', ',', '¡', '¿', '…', '"', '«', '»');
        var folded = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return string.Join(' ', folded.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ParenRegex();

    [GeneratedRegex(@"^(?:(?:the|a|an|to|le|la|les|un|une|des|du|se|el|los|las|una|unos|unas)\s+|l'|s')")]
    private static partial Regex ArticleRegex();
}
