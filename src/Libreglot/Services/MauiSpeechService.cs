using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;

namespace Libreglot.Services;

/// <summary>Native text-to-speech via .NET MAUI Essentials.</summary>
public sealed class MauiSpeechService : ISpeechService
{
    private readonly ConcurrentDictionary<string, Locale?> _locales = new();
    private IEnumerable<Locale>? _available;

    public async Task SpeakAsync(string text, string locale, double rate = 1.0, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        // MAUI's SpeechOptions has no speech-rate setting, so "slow" mode speaks word by word.
        // Native TTS doesn't report progress either: it's estimated by time, and per word in slow mode.
        var options = new SpeechOptions { Locale = await FindLocaleAsync(locale) };

        if (rate >= 0.9)
        {
            await SpeakTrackedAsync(text, options, progress, 0, 1, ct);
            progress?.Report(1);
            return;
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var spoken = 0;
        foreach (var word in words)
        {
            ct.ThrowIfCancellationRequested();
            var from = (double)spoken / text.Length;
            spoken += word.Length + 1;
            await SpeakTrackedAsync(word, options, progress, from, Math.Min(1, (double)spoken / text.Length), ct);
        }

        progress?.Report(1);
    }

    /// <summary>Speaks <paramref name="text"/> while reporting an estimated progress between <paramref name="from"/> and <paramref name="to"/>.</summary>
    private static async Task SpeakTrackedAsync(string text, SpeechOptions options, IProgress<double>? progress, double from, double to, CancellationToken ct)
    {
        progress?.Report(from);
        if (progress is null)
        {
            await TextToSpeech.Default.SpeakAsync(text, options, ct);
            return;
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var expected = SpeechTiming.Estimate(text, 1.0);
        var ticker = Task.Run(async () =>
        {
            var started = DateTime.UtcNow;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
            try
            {
                while (await timer.WaitForNextTickAsync(stop.Token))
                {
                    var fraction = Math.Min((DateTime.UtcNow - started) / expected, SpeechTiming.MaxEstimate);
                    progress.Report(from + (to - from) * fraction);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }, CancellationToken.None);

        try
        {
            await TextToSpeech.Default.SpeakAsync(text, options, ct);
        }
        finally
        {
            await stop.CancelAsync();
            await ticker;
        }

        progress.Report(to);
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
