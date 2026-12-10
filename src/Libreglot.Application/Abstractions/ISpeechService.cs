namespace Libreglot.Application.Abstractions;

/// <summary>Gender of a voice, so the system voice can match the character who speaks.</summary>
public enum VoiceGender
{
    Unknown,
    Female,
    Male
}

/// <summary>
/// Text-to-speech. Each host provides its own implementation
/// (native TTS on MAUI, Web Speech API on the browser).
/// </summary>
public interface ISpeechService
{
    /// <param name="locale">BCP 47 locale of the text, e.g. "en-US" (see <c>Language.SpeechLocale</c>).</param>
    /// <param name="rate">1.0 = normal speed, lower is slower.</param>
    /// <param name="progress">
    /// Receives the spoken fraction (0 to 1). TTS engines don't report a duration, so it comes from word
    /// boundaries when available and from an estimate otherwise; 1 is reported when speech ends.
    /// </param>
    /// <param name="gender">Preferred voice gender (best effort: used when a voice of that gender is installed).</param>
    Task SpeakAsync(string text, string locale, double rate = 1.0, IProgress<double>? progress = null,
        VoiceGender gender = VoiceGender.Unknown, CancellationToken ct = default);
}

/// <summary>Estimates speech duration when the engine doesn't report progress.</summary>
public static class SpeechTiming
{
    /// <summary>Typical TTS speed at rate 1.0 (about 2.5 words per second).</summary>
    public const double CharactersPerSecond = 14;

    /// <summary>Estimates never reach the end on their own; only the end of speech reports 1.</summary>
    public const double MaxEstimate = 0.95;

    public static TimeSpan Estimate(string text, double rate) =>
        TimeSpan.FromSeconds(Math.Max(1, text.Length / (CharactersPerSecond * Math.Max(rate, 0.1))));
}
