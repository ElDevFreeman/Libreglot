namespace Libreglot.Application.Abstractions;

/// <summary>
/// Speech-to-text, used to check the learner's pronunciation. Each host provides its own implementation
/// (the OS recognizer on MAUI, the Web Speech API on the browser).
/// </summary>
public interface ISpeechRecognizer
{
    /// <summary>Whether recognition can work for <paramref name="locale"/> before the learner tries it.</summary>
    Task<SpeechRecognitionError?> CheckAvailabilityAsync(string locale, CancellationToken ct = default);

    /// <summary>
    /// Listens until the learner stops talking (or <see cref="StopAsync"/> is called) and returns what was heard:
    /// one or more alternative transcriptions, the most likely first. Empty when nothing was understood.
    /// </summary>
    /// <param name="locale">BCP 47 locale of the expected speech, e.g. "en-US" (see <c>Language.SpeechLocale</c>).</param>
    /// <param name="partial">Receives the transcription so far while the learner talks.</param>
    /// <exception cref="SpeechRecognitionException">Recognition is unavailable or failed.</exception>
    Task<IReadOnlyList<string>> ListenAsync(string locale, IProgress<string>? partial = null, CancellationToken ct = default);

    /// <summary>Stops listening early; <see cref="ListenAsync"/> returns what was heard so far.</summary>
    Task StopAsync();

    /// <summary>Whether <see cref="OpenSettingsAsync"/> can take the learner to a setting that fixes <paramref name="error"/>.</summary>
    bool CanOpenSettings(SpeechRecognitionError error);

    /// <summary>Opens the system setting that fixes <paramref name="error"/> (microphone access, speech language...).</summary>
    Task OpenSettingsAsync(SpeechRecognitionError error);
}

public enum SpeechRecognitionError
{
    /// <summary>This browser or device has no speech recognition.</summary>
    NotSupported,

    /// <summary>The learner (or the system) blocked the microphone.</summary>
    PermissionDenied,

    NoMicrophone,

    /// <summary>The recognizer doesn't have the course's language (Windows: the speech pack isn't installed).</summary>
    LanguageNotInstalled,

    /// <summary>Windows: "Online speech recognition" is off in the privacy settings.</summary>
    OnlineRecognitionDisabled,

    /// <summary>The recognizer needs an Internet connection and couldn't reach its service.</summary>
    Network,

    Other
}

public sealed class SpeechRecognitionException(SpeechRecognitionError error, string? message = null, Exception? inner = null)
    : Exception(message ?? error.ToString(), inner)
{
    public SpeechRecognitionError Error { get; } = error;
}
