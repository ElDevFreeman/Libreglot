using System.Globalization;
using System.Text;
using System.Text.Json;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Words;

/// <summary>A word of the course with sentences of the course that use it.</summary>
public sealed record DictionaryEntry(VocabularyWord Word, IReadOnlyList<SentenceExercise> Examples);

/// <param name="Words">Vocabulary matching the query, best match first.</param>
/// <param name="Sentences">Course sentences containing the query as a whole word or phrase (also when no word matches).</param>
public sealed record DictionaryResult(IReadOnlyList<DictionaryEntry> Words, IReadOnlyList<SentenceExercise> Sentences)
{
    public static readonly DictionaryResult Empty = new([], []);

    public bool IsEmpty => Words.Count == 0 && Sentences.Count == 0;
}

/// <summary>
/// Offline dictionary over the course content: looks words up by term or translation, shows sentences of the course
/// that use them, and keeps the learner's favorite words.
/// </summary>
public sealed class DictionaryService(IVocabularyRepository vocabulary, ISentenceRepository sentences, IPreferenceStore preferences)
{
    public const int MaxWords = 30;
    public const int MaxExamples = 5;
    public const int MaxSentences = 10;

    private enum Rank { Exact, Prefix, WordStart, Contains, None }

    /// <summary>
    /// Words whose term or translation matches the query (case and accents don't count), ranked exact, then prefix,
    /// then start of a later word, then anywhere. Empty for a blank query.
    /// </summary>
    public async Task<DictionaryResult> SearchAsync(string courseId, string query, CancellationToken ct = default)
    {
        var needle = Normalize(query ?? "");
        if (needle.Length == 0) return DictionaryResult.Empty;

        var words = await vocabulary.GetAllAsync(courseId, ct);
        var all = (await sentences.GetByLevelAsync(courseId, null, ct))
            .Select(s => (Sentence: s, Text: Normalize(s.Sentence)))
            .ToList();

        var entries = words
            .Select(w => (Word: w, Rank: Best(RankOf(w.Term, needle), RankOf(w.Translation, needle))))
            .Where(m => m.Rank != Rank.None)
            .OrderBy(m => m.Rank)
            .DistinctBy(m => (m.Word.Term, m.Word.Translation))
            .Take(MaxWords)
            .Select(m => new DictionaryEntry(m.Word, SentencesWith(all, Normalize(m.Word.Term), MaxExamples)))
            .ToList();

        return new DictionaryResult(entries, SentencesWith(all, needle, MaxSentences));
    }

    /// <summary>Favorite words of the course, the most recently added first; terms no longer in the course are skipped.</summary>
    public async Task<IReadOnlyList<VocabularyWord>> GetFavoritesAsync(string courseId, CancellationToken ct = default)
    {
        var terms = await LoadFavoritesAsync(courseId, ct);
        if (terms.Count == 0) return [];

        var byTerm = (await vocabulary.GetAllAsync(courseId, ct))
            .DistinctBy(w => w.Term, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(w => w.Term, StringComparer.OrdinalIgnoreCase);

        return terms.Select(t => byTerm.GetValueOrDefault(t)).OfType<VocabularyWord>().ToList();
    }

    public async Task<bool> IsFavoriteAsync(string courseId, string term, CancellationToken ct = default) =>
        (await LoadFavoritesAsync(courseId, ct)).Contains(term, StringComparer.OrdinalIgnoreCase);

    /// <summary>Marks or unmarks the word as favorite.</summary>
    /// <returns>Whether it is a favorite now.</returns>
    public async Task<bool> ToggleFavoriteAsync(string courseId, string term, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        var terms = await LoadFavoritesAsync(courseId, ct);
        var removed = terms.RemoveAll(t => string.Equals(t, term, StringComparison.OrdinalIgnoreCase)) > 0;
        if (!removed) terms.Insert(0, term);

        await preferences.SetAsync(FavoritesKey(courseId), JsonSerializer.Serialize(terms), ct);
        return !removed;
    }

    public static string FavoritesKey(string courseId) => $"dictionary.favorites.{courseId}";

    private async Task<List<string>> LoadFavoritesAsync(string courseId, CancellationToken ct)
    {
        var json = await preferences.GetAsync(FavoritesKey(courseId), ct);
        if (string.IsNullOrWhiteSpace(json)) return [];

        try
        {
            return JsonSerializer.Deserialize<List<string?>>(json)?.OfType<string>().Where(t => t.Length > 0).ToList() ?? [];
        }
        catch (JsonException)
        {
            // A damaged value shouldn't break the page: start again with no favorites.
            return [];
        }
    }

    private static IReadOnlyList<SentenceExercise> SentencesWith(IEnumerable<(SentenceExercise Sentence, string Text)> all, string phrase, int max) =>
        phrase.Length == 0 ? [] : all.Where(s => ContainsWholeWords(s.Text, phrase)).Select(s => s.Sentence).Take(max).ToList();

    private static Rank Best(Rank a, Rank b) => a < b ? a : b;

    private static Rank RankOf(string text, string needle)
    {
        var value = Normalize(text);
        if (value.Length == 0) return Rank.None;
        if (value == needle) return Rank.Exact;
        if (value.StartsWith(needle, StringComparison.Ordinal)) return Rank.Prefix;

        var index = value.IndexOf(needle, StringComparison.Ordinal);
        if (index < 0) return Rank.None;
        for (; index >= 0; index = value.IndexOf(needle, index + 1, StringComparison.Ordinal))
            if (!char.IsLetterOrDigit(value[index - 1])) return Rank.WordStart;
        return Rank.Contains;
    }

    /// <summary>The phrase appears with no letter or digit right before or after it ("apple." and "apple," count, "apples" doesn't).</summary>
    private static bool ContainsWholeWords(string text, string phrase)
    {
        for (var index = text.IndexOf(phrase, StringComparison.Ordinal); index >= 0;
             index = text.IndexOf(phrase, index + 1, StringComparison.Ordinal))
        {
            var end = index + phrase.Length;
            if ((index == 0 || !char.IsLetterOrDigit(text[index - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                return true;
        }

        return false;
    }

    /// <summary>Lower case, single spaces, no accents: "Café " and "cafe" are the same.</summary>
    private static string Normalize(string text)
    {
        var decomposed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Replace('’', '\'')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
