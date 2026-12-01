namespace Libreglot.Application.Abstractions;

/// <summary>
/// Text-to-speech. Each host provides its own implementation
/// (native TTS on MAUI, Web Speech API on the browser).
/// </summary>
public interface ISpeechService
{
    /// <param name="locale">BCP 47 locale of the text, e.g. "en-US" (see <c>Language.SpeechLocale</c>).</param>
    /// <param name="rate">1.0 = normal speed, lower is slower.</param>
    Task SpeakAsync(string text, string locale, double rate = 1.0, CancellationToken ct = default);
}
