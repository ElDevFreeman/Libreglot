using Libreglot.Application.Abstractions;
using Microsoft.JSInterop;

namespace Libreglot.Shared.Services;

/// <summary>Plays bundled audio with an HTML &lt;audio&gt; element (works in the browser and in the MAUI WebView).</summary>
public sealed class WebAudioPlayer(IJSRuntime js) : IAudioPlayer, IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async Task<bool> TryPlayAsync(string url, double rate = 1.0, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", ct, "./_content/Libreglot.Shared/js/audio.js");

        using var callback = progress is null ? null : DotNetObjectReference.Create(new ProgressCallback(progress));
        return await _module.InvokeAsync<bool>("play", ct, url, rate, callback);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("stop");
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private sealed class ProgressCallback(IProgress<double> progress)
    {
        [JSInvokable]
        public void Report(double value) => progress.Report(value);
    }
}
