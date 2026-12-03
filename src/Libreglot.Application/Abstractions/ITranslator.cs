using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;

namespace Libreglot.Application.Abstractions;

/// <summary>Translates text on demand (the learner asks for it), so the free quotas last.</summary>
public interface ITranslator
{
    /// <summary>The translation, or null when the service can't be reached or its daily quota ran out.</summary>
    Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default);
}

/// <summary>
/// <see cref="ITranslator"/> over MyMemory (https://mymemory.translated.net): free, no key or account, and it allows
/// calls from the browser, so each device uses its own daily quota (about 5,000 characters) instead of a shared one.
/// Translations are kept in memory so asking twice costs nothing.
/// </summary>
public sealed class MyMemoryTranslator(HttpClient http) : ITranslator
{
    private const int MaxLength = 500;
    private readonly ConcurrentDictionary<(string, string, string), string> _cache = new();

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        text = text.Trim();
        if (text.Length is 0 or > MaxLength) return null;
        var key = (text.ToLowerInvariant(), from, to);
        if (_cache.TryGetValue(key, out var cached)) return cached;

        try
        {
            var url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(text)}&langpair={from}|{to}";
            using var doc = await http.GetFromJsonAsync<JsonDocument>(url, ct);
            if (doc is null || Best(doc.RootElement, text) is not { } translation) return null;
            _cache[key] = translation;
            return translation;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// MyMemory mixes machine translation with human memories, some of which just repeat the original
    /// ("I don't know why" → "I don't know why"); the best one that actually translates wins.
    /// </summary>
    public static string? Best(JsonElement root, string text)
    {
        if (root.TryGetProperty("quotaFinished", out var quota) && quota.ValueKind == JsonValueKind.True) return null;
        if (root.TryGetProperty("responseStatus", out var status) && status.ValueKind == JsonValueKind.Number && status.GetInt32() != 200) return null;

        var candidates = new List<(string Text, double Match)>();
        if (root.TryGetProperty("responseData", out var data) && Text(data, "translatedText") is { } main)
            candidates.Add((main, 1));
        if (root.TryGetProperty("matches", out var matches) && matches.ValueKind == JsonValueKind.Array)
            foreach (var m in matches.EnumerateArray())
                if (Text(m, "translation") is { } t)
                    candidates.Add((t, m.TryGetProperty("match", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDouble() : 0));

        return candidates
            .Where(c => c.Text.Length > 0 && !c.Text.Contains('<') && !string.Equals(c.Text.Trim(), text, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.Match)
            .Select(c => c.Text.Trim())
            .FirstOrDefault();
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
