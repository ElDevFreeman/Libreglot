namespace Libreglot.Application.Abstractions;

/// <summary>
/// Text-to-speech. Each host provides its own implementation
/// (native TTS on MAUI, Web Speech API on the browser).
/// </summary>
public interface ISpeechService
{
    /// <param name="rate">1.0 = normal speed, lower is slower.</param>
    Task SpeakAsync(string text, double rate = 1.0, CancellationToken ct = default);
}
