using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;

namespace Libreglot.Services;

/// <summary>Native text-to-speech via .NET MAUI Essentials.</summary>
public sealed class MauiSpeechService : ISpeechService
{
    private readonly ConcurrentDictionary<(string, VoiceGender), Locale?> _locales = new();
    private IEnumerable<Locale>? _available;

    public async Task SpeakAsync(string text, string locale, double rate = 1.0, IProgress<double>? progress = null,
        VoiceGender gender = VoiceGender.Unknown, CancellationToken ct = default)
    {
        // MAUI's SpeechOptions has no speech-rate setting, so "slow" mode speaks word by word.
        // Native TTS doesn't report progress either: it's estimated by time, and per word in slow mode.
        var voice = await FindLocaleAsync(locale, gender);
        var options = new SpeechOptions { Locale = voice };
        // Best effort for the character's gender: a voice whose name says it (Windows, iOS); otherwise the pitch hints at it.
        if (gender != VoiceGender.Unknown && GenderOf(voice) != gender) options.Pitch = gender == VoiceGender.Female ? 1.25f : 0.8f;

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

    private static VoiceGender GenderOf(Locale? voice) =>
        voice is null ? VoiceGender.Unknown
        : VoiceNames.GenderOf(voice.Name) is var byName and not VoiceGender.Unknown ? byName
        : VoiceNames.GenderOf(voice.Id);

    private async Task<Locale?> FindLocaleAsync(string locale, VoiceGender gender)
    {
        if (_locales.TryGetValue((locale, gender), out var cached)) return cached;

        _available ??= (await TextToSpeech.Default.GetLocalesAsync()).ToList();

        var parts = locale.Split('-', 2);
        var language = parts[0];
        var country = parts.Length > 1 ? parts[1] : null;

        bool SameLanguage(Locale l) => l.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase);

        bool SameCountry(Locale l) => SameLanguage(l) && string.Equals(l.Country, country, StringComparison.OrdinalIgnoreCase);

        var match = (gender == VoiceGender.Unknown ? null
                        : _available.FirstOrDefault(l => SameCountry(l) && GenderOf(l) == gender)
                          ?? _available.FirstOrDefault(l => SameLanguage(l) && GenderOf(l) == gender))
                    ?? _available.FirstOrDefault(SameCountry)
                    ?? _available.FirstOrDefault(SameLanguage);

        return _locales[(locale, gender)] = match;
    }
}
