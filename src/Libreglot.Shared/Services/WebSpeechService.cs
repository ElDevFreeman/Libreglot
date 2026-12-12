using Libreglot.Application.Abstractions;
using Microsoft.JSInterop;

namespace Libreglot.Shared.Services;

/// <summary>Text-to-speech using the browser's Web Speech API.</summary>
public sealed class WebSpeechService(IJSRuntime js) : ISpeechService, IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async Task SpeakAsync(string text, string locale, double rate = 1.0, IProgress<double>? progress = null,
        VoiceGender gender = VoiceGender.Unknown, CancellationToken ct = default)
    {
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", ct, "./_content/Libreglot.Shared/js/speech.js");

        using var callback = progress is null ? null : DotNetObjectReference.Create(new ProgressCallback(progress));
        await _module.InvokeVoidAsync("speak", ct, text, locale, rate, callback, GenderName(gender));
    }

    private static string? GenderName(VoiceGender gender) => gender switch
    {
        VoiceGender.Female => "female",
        VoiceGender.Male => "male",
        _ => null
    };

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

    private sealed class ProgressCallback(IProgress<double> progress)
    {
        [JSInvokable]
        public void Report(double value) => progress.Report(value);
    }
}
