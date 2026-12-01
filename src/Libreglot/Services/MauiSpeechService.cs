using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;

namespace Libreglot.Services;

/// <summary>Native text-to-speech via .NET MAUI Essentials.</summary>
public sealed class MauiSpeechService : ISpeechService
{
    private readonly ConcurrentDictionary<string, Locale?> _locales = new();
    private IEnumerable<Locale>? _available;

    public async Task SpeakAsync(string text, string locale, double rate = 1.0, CancellationToken ct = default)
    {
        // MAUI's SpeechOptions has no speech-rate setting, so "slow" mode speaks word by word.
        var options = new SpeechOptions { Locale = await FindLocaleAsync(locale) };

        if (rate >= 0.9)
        {
            await TextToSpeech.Default.SpeakAsync(text, options, ct);
            return;
        }

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            ct.ThrowIfCancellationRequested();
            await TextToSpeech.Default.SpeakAsync(word, options, ct);
        }
    }

    private async Task<Locale?> FindLocaleAsync(string locale)
    {
        if (_locales.TryGetValue(locale, out var cached)) return cached;

        _available ??= (await TextToSpeech.Default.GetLocalesAsync()).ToList();

        var parts = locale.Split('-', 2);
        var language = parts[0];
        var country = parts.Length > 1 ? parts[1] : null;

        bool SameLanguage(Locale l) => l.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase);

        var match = _available.FirstOrDefault(l => SameLanguage(l) && string.Equals(l.Country, country, StringComparison.OrdinalIgnoreCase))
                    ?? _available.FirstOrDefault(SameLanguage);

        return _locales[locale] = match;
    }
}
