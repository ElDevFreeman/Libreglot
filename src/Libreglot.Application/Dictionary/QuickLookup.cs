using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;

// Same namespace as DictionaryService: a "Dictionary" namespace would hide Dictionary<TKey, TValue> across the project.
namespace Libreglot.Application.Words;

public enum QuickLookupSource { Course, Online }

/// <summary>One row of the quick lookup in the top bar.</summary>
/// <param name="Word">The course word, null for a word only the online dictionary may know.</param>
/// <param name="Translation">Every course translation of the term, null when it isn't a course word.</param>
public sealed record QuickLookupItem(string Term, string? Translation, QuickLookupSource Source, VocabularyWord? Word,
    IReadOnlyList<SentenceExercise> Examples);

/// <summary>What the online dictionary adds to the preview of a word.</summary>
public sealed record OnlinePreview(string? Phonetic, string? PartOfSpeech, string? Definition);

/// <summary>Pure helpers of the quick lookup: the rows of the dropdown, keyboard moves and the online preview.</summary>
public static class QuickLookup
{
    public const int MaxItems = 6;

    private static readonly Dictionary<string, string> PartsOfSpeech = new(StringComparer.OrdinalIgnoreCase)
    {
        ["noun"] = "sustantivo",
        ["verb"] = "verbo",
        ["adjective"] = "adjetivo",
        ["adverb"] = "adverbio",
        ["pronoun"] = "pronombre",
        ["preposition"] = "preposición",
        ["conjunction"] = "conjunción",
        ["interjection"] = "interjección"
    };

    /// <summary>
    /// The rows of the dropdown: course words in the dictionary's rank, one row per term (its translations joined),
    /// then the query itself as an online row when it isn't a course word, so it can still be looked up and saved.
    /// The online row is kept even when the course words fill the list.
    /// </summary>
    public static IReadOnlyList<QuickLookupItem> Items(DictionaryResult result, string query, bool includeOnline, int max = MaxItems)
    {
        var term = string.Join(' ', (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (term.Length == 0 || max <= 0) return [];

        var items = result.Words
            .GroupBy(e => e.Word.Term, StringComparer.OrdinalIgnoreCase)
            .Select(g => new QuickLookupItem(g.First().Word.Term,
                string.Join(", ", g.Select(e => e.Word.Translation).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)),
                QuickLookupSource.Course, g.First().Word, g.First().Examples))
            .ToList();

        var needle = Normalize(term);
        var online = includeOnline && !result.Words.Any(e => Normalize(e.Word.Term) == needle || Normalize(e.Word.Translation) == needle);
        var courseRows = items.Take(online ? max - 1 : max).ToList();
        if (online) courseRows.Add(new QuickLookupItem(term, null, QuickLookupSource.Online, null, result.Sentences.Take(DictionaryService.MaxExamples).ToList()));
        return courseRows;
    }

    /// <summary>The next row for ↑/↓, wrapping at both ends; -1 when the list is empty.</summary>
    public static int Move(int index, int delta, int count)
    {
        if (count <= 0) return -1;
        if (index < 0 || index >= count) return delta >= 0 ? 0 : count - 1;
        return ((index + delta) % count + count) % count;
    }

    /// <summary>Phonetic, part of speech and first definition of the online entries for exactly this term.</summary>
    public static OnlinePreview? Preview(OnlineDictionaryLookup? lookup, string term)
    {
        if (lookup is not { Status: OnlineLookupStatus.Found }) return null;
        var entries = lookup.Entries.Where(e => string.Equals(e.Word.Trim(), term.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (entries.Count == 0) entries = lookup.Entries.ToList();

        var phonetic = entries.Select(e => e.Phonetic).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));
        var meaning = entries.SelectMany(e => e.Meanings).FirstOrDefault(m => m.Definitions.Count > 0);
        if (phonetic is null && meaning is null) return null;
        return new OnlinePreview(phonetic,
            string.IsNullOrWhiteSpace(meaning?.PartOfSpeech) ? null : PartOfSpeech(meaning.PartOfSpeech),
            meaning?.Definitions[0].Definition);
    }

    /// <summary>The part of speech in Spanish ("noun" → "sustantivo"); unknown ones stay as the dictionary wrote them.</summary>
    public static string PartOfSpeech(string value) => PartsOfSpeech.GetValueOrDefault(value.Trim(), value);

    /// <summary>The sentence split around the first whole-word use of the term (case doesn't count); all in Before when absent.</summary>
    public static (string Before, string Match, string After) Highlight(string sentence, string term)
    {
        term = term.Trim();
        if (term.Length > 0)
            for (var i = sentence.IndexOf(term, StringComparison.OrdinalIgnoreCase); i >= 0;
                 i = sentence.IndexOf(term, i + 1, StringComparison.OrdinalIgnoreCase))
            {
                var end = i + term.Length;
                if ((i == 0 || !char.IsLetterOrDigit(sentence[i - 1])) && (end == sentence.Length || !char.IsLetterOrDigit(sentence[end])))
                    return (sentence[..i], sentence[i..end], sentence[end..]);
            }

        return (sentence, "", "");
    }

    /// <summary>Lower case without accents, as the dictionary search compares: "Café" and "cafe" are the same.</summary>
    private static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Trim().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
