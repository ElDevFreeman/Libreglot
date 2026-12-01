namespace Libreglot.Application.Abstractions;

/// <summary>Plays pregenerated audio files bundled with the app.</summary>
public interface IAudioPlayer
{
    /// <param name="url">Path of the file relative to the app root.</param>
    /// <param name="rate">1.0 = normal speed, lower is slower (pitch is preserved).</param>
    /// <param name="progress">Receives the played fraction (0 to 1).</param>
    /// <returns><c>false</c> if the file doesn't exist or can't be played, so the caller can fall back to TTS.</returns>
    Task<bool> TryPlayAsync(string url, double rate = 1.0, IProgress<double>? progress = null, CancellationToken ct = default);
}
