using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace Libreglot.Application.Abstractions;

/// <summary>Looks a word up in an online dictionary (definitions, part of speech, phonetic, examples).</summary>
public interface IOnlineDictionary
{
    /// <summary>What the dictionary knows about <paramref name="word"/>; never throws for network trouble, only for the caller's cancellation.</summary>
    Task<OnlineDictionaryLookup> LookupAsync(string word, string languageCode, CancellationToken ct = default);
}

public enum OnlineLookupStatus { Found, NotFound, Unavailable, NotSupported }

public sealed record OnlineDictionaryLookup(OnlineLookupStatus Status, IReadOnlyList<OnlineDictionaryEntry> Entries)
{
    public static OnlineDictionaryLookup NotFound { get; } = new(OnlineLookupStatus.NotFound, []);
    public static OnlineDictionaryLookup Unavailable { get; } = new(OnlineLookupStatus.Unavailable, []);
    public static OnlineDictionaryLookup NotSupported { get; } = new(OnlineLookupStatus.NotSupported, []);
    public static OnlineDictionaryLookup Found(IReadOnlyList<OnlineDictionaryEntry> entries) => new(OnlineLookupStatus.Found, entries);
}

public sealed record OnlineDictionaryEntry(string Word, string? Phonetic, string? AudioUrl, IReadOnlyList<OnlineMeaning> Meanings);

public sealed record OnlineMeaning(string PartOfSpeech, IReadOnlyList<OnlineDefinition> Definitions, IReadOnlyList<string> Synonyms);

public sealed record OnlineDefinition(string Definition, string? Example);

/// <summary>
/// <see cref="IOnlineDictionary"/> over Free Dictionary API (https://dictionaryapi.dev): free, no key, English only.
/// Found and not-found answers are kept in memory so asking twice costs nothing; failures are retried next time.
/// </summary>
public sealed class FreeDictionaryApi(HttpClient http) : IOnlineDictionary
{
    private const int MaxLength = 60;
    private const int MaxDefinitions = 3;
    private readonly ConcurrentDictionary<(string, string), OnlineDictionaryLookup> _cache = new();

    public async Task<OnlineDictionaryLookup> LookupAsync(string word, string languageCode, CancellationToken ct = default)
    {
        if (!string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase)) return OnlineDictionaryLookup.NotSupported;
        word = word.Trim();
        if (word.Length is 0 or > MaxLength) return OnlineDictionaryLookup.NotFound;
        var key = (word.ToLowerInvariant(), "en");
        if (_cache.TryGetValue(key, out var cached)) return cached;

        try
        {
            var url = $"https://api.dictionaryapi.dev/api/v2/entries/en/{Uri.EscapeDataString(word)}";
            using var response = await http.GetAsync(url, ct);
            OnlineDictionaryLookup lookup;
            if (response.StatusCode == HttpStatusCode.NotFound) lookup = OnlineDictionaryLookup.NotFound;
            else
            {
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var entries = Parse(doc.RootElement);
                lookup = entries.Count == 0 ? OnlineDictionaryLookup.NotFound : OnlineDictionaryLookup.Found(entries);
            }
            _cache[key] = lookup;
            return lookup;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return OnlineDictionaryLookup.Unavailable;
        }
    }

    /// <summary>Reads the API's array of entries, skipping anything malformed and keeping a few definitions per meaning.</summary>
    public static IReadOnlyList<OnlineDictionaryEntry> Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array) return [];
        var entries = new List<OnlineDictionaryEntry>();
        foreach (var e in root.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object || Text(e, "word") is not { } word) continue;

            var phonetic = Text(e, "phonetic");
            string? audio = null;
            foreach (var p in Items(e, "phonetics"))
            {
                phonetic ??= Text(p, "text");
                audio ??= Text(p, "audio");
            }

            var meanings = new List<OnlineMeaning>();
            foreach (var m in Items(e, "meanings"))
            {
                var definitions = Items(m, "definitions")
                    .Select(d => Text(d, "definition") is { } text ? new OnlineDefinition(text, Text(d, "example")) : null)
                    .OfType<OnlineDefinition>()
                    .Take(MaxDefinitions)
                    .ToList();
                var synonyms = Strings(m, "synonyms");
                meanings.Add(new OnlineMeaning(Text(m, "partOfSpeech") ?? "", definitions, synonyms));
            }

            entries.Add(new OnlineDictionaryEntry(word, phonetic, audio, meanings));
        }
        return entries;
    }

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Array
            ? p.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object)
            : [];

    private static List<string> Strings(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Array
            ? p.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Select(i => i.GetString()!.Trim()).Where(s => s.Length > 0).ToList()
            : [];

    /// <summary>A non-blank string property, trimmed; the API sends "" for missing audio.</summary>
    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
            && p.GetString()!.Trim() is { Length: > 0 } s ? s : null;
}
