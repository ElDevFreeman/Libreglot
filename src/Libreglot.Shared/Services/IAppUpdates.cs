namespace Libreglot.Shared.Services;

/// <summary>A newer version of the installed app, published on GitHub Releases.</summary>
public sealed record AppUpdate(string Version);

/// <summary>
/// Checks for a newer version of the installed app and installs it. Only the MAUI app registers one; the web updates
/// itself (service worker).
/// </summary>
public interface IAppUpdates
{
    /// <summary>The newer version, or null when this one is the latest or it can't be checked (offline).</summary>
    Task<AppUpdate?> CheckAsync(CancellationToken ct = default);

    /// <summary>Downloads and opens the installer (Windows) or the APK download (Android).</summary>
    Task InstallAsync(AppUpdate update, IProgress<double>? progress = null, CancellationToken ct = default);
}
