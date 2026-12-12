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
/// Asks every free translator in order (MyMemory, Google, Apertium, then LibreTranslate when configured) until one
/// answers, so a service that is down or out of quota only hands over to the next one.
/// Translations are kept in memory so asking twice costs nothing.
/// </summary>
public sealed class TranslatorChain(IReadOnlyList<ITranslator> translators) : ITranslator
{
    public const int MaxLength = 500;
    private readonly ConcurrentDictionary<(string, string, string), string> _cache = new();

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        text = text.Trim();
        if (text.Length is 0 or > MaxLength) return null;
        var key = (text.ToLowerInvariant(), from, to);
        if (_cache.TryGetValue(key, out var cached)) return cached;

        foreach (var translator in translators)
        {
            ct.ThrowIfCancellationRequested();
            if (await translator.TranslateAsync(text, from, to, ct) is { Length: > 0 } translation)
                return _cache[key] = translation;
        }
        return null;
    }
}

/// <summary>Shared plumbing: one GET or POST that answers null instead of failing.</summary>
public abstract class HttpTranslator(HttpClient http) : ITranslator
{
    protected HttpClient Http { get; } = http;

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        text = text.Trim();
        if (text.Length is 0 or > TranslatorChain.MaxLength) return null;
        try
        {
            var translation = await AskAsync(text, from, to, ct);
            return string.IsNullOrWhiteSpace(translation) ? null : translation.Trim();
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException
                                      or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    protected abstract Task<string?> AskAsync(string text, string from, string to, CancellationToken ct);

    protected static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}

/// <summary>
/// MyMemory (https://mymemory.translated.net): free, no key or account, and it allows calls from the browser, so each
/// device uses its own daily quota (about 5,000 characters) instead of a shared one. The characters sent are counted
/// per day (UTC) and, once the limit is reached or the service says it ran out, MyMemory is skipped until tomorrow.
/// </summary>
public sealed class MyMemoryTranslator(HttpClient http, TimeProvider? clock = null) : HttpTranslator(http)
{
    public const int DailyCharacters = 5000;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private DateOnly _day;
    private int _used;

    /// <summary>Characters still available today.</summary>
    public int Remaining
    {
        get { lock (_gate) { Roll(); return DailyCharacters - _used; } }
    }

    protected override async Task<string?> AskAsync(string text, string from, string to, CancellationToken ct)
    {
        lock (_gate)
        {
            Roll();
            if (_used + text.Length > DailyCharacters) return null;
            _used += text.Length;
        }

        var url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(text)}&langpair={from}|{to}";
        using var doc = await Http.GetFromJsonAsync<JsonDocument>(url, ct);
        if (doc is null) return null;
        if (doc.RootElement.TryGetProperty("quotaFinished", out var quota) && quota.ValueKind == JsonValueKind.True)
            lock (_gate) _used = DailyCharacters;
        return Best(doc.RootElement, text);
    }

    private void Roll()
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        if (today == _day) return;
        _day = today;
        _used = 0;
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
}

/// <summary>
/// Google Translate's free web endpoint (client=gtx): no key and it allows calls from the browser. It is unofficial,
/// so it may throttle or stop working; the chain then moves on.
/// </summary>
public sealed class GoogleFreeTranslator(HttpClient http) : HttpTranslator(http)
{
    protected override async Task<string?> AskAsync(string text, string from, string to, CancellationToken ct)
    {
        var url = $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={from}&tl={to}&dt=t&q={Uri.EscapeDataString(text)}";
        using var doc = await Http.GetFromJsonAsync<JsonDocument>(url, ct);
        if (doc?.RootElement is not { ValueKind: JsonValueKind.Array } root || root.GetArrayLength() == 0
            || root[0].ValueKind != JsonValueKind.Array) return null;
        var parts = root[0].EnumerateArray()
            .Where(s => s.ValueKind == JsonValueKind.Array && s.GetArrayLength() > 0 && s[0].ValueKind == JsonValueKind.String)
            .Select(s => s[0].GetString());
        var translation = string.Concat(parts);
        return string.Equals(translation.Trim(), text, StringComparison.OrdinalIgnoreCase) ? null : translation;
    }
}

/// <summary>
/// Apertium (https://apertium.org): free and open source rule-based translation, no key, allows calls from the browser.
/// It covers fewer languages and marks words it doesn't know with "*"; those count as no translation.
/// </summary>
public sealed class ApertiumTranslator(HttpClient http) : HttpTranslator(http)
{
    private static readonly Dictionary<string, string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = "eng", ["es"] = "spa", ["fr"] = "fra", ["it"] = "ita", ["pt"] = "por", ["ca"] = "cat",
        ["gl"] = "glg", ["eu"] = "eus", ["ro"] = "ron", ["oc"] = "oci", ["an"] = "arg",
    };

    protected override async Task<string?> AskAsync(string text, string from, string to, CancellationToken ct)
    {
        if (!Codes.TryGetValue(from, out var source) || !Codes.TryGetValue(to, out var target)) return null;
        var url = $"https://apertium.org/apy/translate?langpair={Uri.EscapeDataString($"{source}|{target}")}&q={Uri.EscapeDataString(text)}";
        using var doc = await Http.GetFromJsonAsync<JsonDocument>(url, ct);
        if (doc is null || !doc.RootElement.TryGetProperty("responseData", out var data)) return null;
        var translation = Text(data, "translatedText");
        return translation is null || translation.Contains('*') ? null : translation;
    }
}

/// <summary>
/// LibreTranslate (https://libretranslate.com): open source. The public server now asks for an API key, so it only
/// joins the chain when an instance (a self-hosted one is free) and, if it needs one, a key are configured.
/// </summary>
public sealed class LibreTranslateTranslator(HttpClient http, Uri endpoint, string? apiKey = null) : HttpTranslator(http)
{
    protected override async Task<string?> AskAsync(string text, string from, string to, CancellationToken ct)
    {
        var body = new Dictionary<string, string> { ["q"] = text, ["source"] = from, ["target"] = to, ["format"] = "text" };
        if (!string.IsNullOrWhiteSpace(apiKey)) body["api_key"] = apiKey;
        using var response = await Http.PostAsJsonAsync(new Uri(endpoint, "translate"), body, ct);
        if (!response.IsSuccessStatusCode) return null;
        using var doc = await response.Content.ReadFromJsonAsync<JsonDocument>(ct);
        return doc is null ? null : Text(doc.RootElement, "translatedText");
    }
}
