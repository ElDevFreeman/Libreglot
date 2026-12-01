using Microsoft.JSInterop;

namespace Libreglot.Shared.Services;

public enum Sound
{
    Success,
    Error,
    Almost,
    Match,
    Tap,
    Untap,
    Complete,
    Streak
}

/// <summary>Short feedback sounds (wwwroot/js/sounds.js). Failures are ignored: sounds are never essential.</summary>
public sealed class SoundEffects(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async Task PlayAsync(Sound sound)
    {
        try
        {
            await (await ModuleAsync()).InvokeVoidAsync("play", sound.ToString().ToLowerInvariant());
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
        }
    }

    public async Task<bool> IsEnabledAsync() => await (await ModuleAsync()).InvokeAsync<bool>("isEnabled");

    public async Task SetEnabledAsync(bool enabled) => await (await ModuleAsync()).InvokeVoidAsync("setEnabled", enabled);

    private async Task<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/Libreglot.Shared/js/sounds.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;
        try
        {
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }
}
