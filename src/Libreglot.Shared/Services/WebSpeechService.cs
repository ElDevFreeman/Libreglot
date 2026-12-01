using Libreglot.Application.Abstractions;
using Microsoft.JSInterop;

namespace Libreglot.Shared.Services;

/// <summary>Text-to-speech using the browser's Web Speech API.</summary>
public sealed class WebSpeechService(IJSRuntime js) : ISpeechService, IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async Task SpeakAsync(string text, string locale, double rate = 1.0, CancellationToken ct = default)
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", ct, "./_content/Libreglot.Shared/js/speech.js");
        await _module.InvokeVoidAsync("speak", ct, text, locale, rate);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("cancel");
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }
}
