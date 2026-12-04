using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;
using Libreglot.Shared.Services;

namespace Libreglot.Services;

/// <summary>
/// Updates from the repository's GitHub Releases (.github/workflows/android.yml publishes them as <c>v1.0.N</c> with
/// Libreglot.apk and Libreglot-Setup.exe). The installed version is the one the app was built with (Libreglot.csproj).
/// </summary>
internal sealed class GitHubAppUpdates : IAppUpdates
{
    private const string Repository = "ElDevFreeman/Libreglot";
    private const string Downloads = $"https://github.com/{Repository}/releases/latest/download/";

    private static readonly HttpClient Http = CreateClient();

    public async Task<AppUpdate?> CheckAsync(CancellationToken ct = default)
    {
        if (Current() is not { } current) return null;
        try
        {
            var release = await Http.GetFromJsonAsync<Release>($"https://api.github.com/repos/{Repository}/releases/latest", ct);
            return release is { TagName: { } tag } && Parse(tag) is { } latest && latest > current
                ? new AppUpdate(latest.ToString())
                : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public async Task InstallAsync(AppUpdate update, IProgress<double>? progress = null, CancellationToken ct = default)
    {
#if WINDOWS
        // The installer replaces the app's files (Inno Setup closes it first) and opens the new version at the end.
        var path = Path.Combine(Path.GetTempPath(), $"Libreglot-Setup-{update.Version}.exe");
        using (var response = await Http.GetAsync(Downloads + "Libreglot-Setup.exe", HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var file = File.Create(path);
            var buffer = new byte[81920];
            long done = 0;
            for (int read; (read = await source.ReadAsync(buffer, ct)) > 0;)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        Microsoft.Maui.Controls.Application.Current?.Quit();
#else
        // Android installs an APK the person opens from the downloads; the browser does the download.
        await Launcher.Default.OpenAsync(new Uri(Downloads + "Libreglot.apk"));
#endif
    }

    private static Version? Current() =>
        Parse(typeof(GitHubAppUpdates).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "LibreglotVersion")?.Value);

    /// <summary>"v1.0.12" or "1.0.12" → 1.0.12.</summary>
    private static Version? Parse(string? text) =>
        Version.TryParse(text?.TrimStart('v', 'V'), out var version) ? version : null;

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        // GitHub's API requires a User-Agent.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Libreglot/1.0 (open-source language learning app)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return http;
    }

    private sealed record Release([property: JsonPropertyName("tag_name")] string? TagName);
}
