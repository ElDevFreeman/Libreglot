using Libreglot.Application.Abstractions;

namespace Libreglot.Services;

/// <summary>Native text-to-speech via .NET MAUI Essentials.</summary>
public sealed class MauiSpeechService : ISpeechService
{
    private Locale? _englishLocale;

    public async Task SpeakAsync(string text, double rate = 1.0, CancellationToken ct = default)
    {
        _englishLocale ??= (await TextToSpeech.Default.GetLocalesAsync())
            .FirstOrDefault(l => l.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                                 && (l.Country is "US" or "us"))
            ?? (await TextToSpeech.Default.GetLocalesAsync())
            .FirstOrDefault(l => l.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase));

        // MAUI's SpeechOptions has no speech-rate setting, so "slow" mode speaks word by word.
        var options = new SpeechOptions { Locale = _englishLocale };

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
}
