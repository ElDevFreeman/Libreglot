using Libreglot.Application.Abstractions;
using Microsoft.JSInterop;

namespace Libreglot.Shared.Services;

/// <summary>Speech recognition using the browser's Web Speech API (Chrome, Edge and Safari; not Firefox).</summary>
public sealed class WebSpeechRecognizer(IJSRuntime js) : ISpeechRecognizer, IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async ValueTask<IJSObjectReference> ModuleAsync(CancellationToken ct = default) =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", ct, "./_content/Libreglot.Shared/js/recognition.js");

    public async Task<SpeechRecognitionError?> CheckAvailabilityAsync(string locale, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        return await module.InvokeAsync<bool>("isSupported", ct) ? null : SpeechRecognitionError.NotSupported;
    }

    public async Task<IReadOnlyList<string>> ListenAsync(string locale, IProgress<string>? partial = null, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        using var callback = partial is null ? null : DotNetObjectReference.Create(new PartialCallback(partial));
        await using var abort = ct.Register(() => _ = module.InvokeVoidAsync("abort").AsTask());

        // No cancellation token on the call itself: listening can take longer than the default JS interop timeout.
        var result = await module.InvokeAsync<ListenResult>("listen", CancellationToken.None, locale, callback);
        ct.ThrowIfCancellationRequested();

        if (result.Error is { } error)
        {
            throw new SpeechRecognitionException(
                Enum.TryParse<SpeechRecognitionError>(error, out var parsed) ? parsed : SpeechRecognitionError.Other, result.Detail);
        }
        return result.Alternatives;
    }

    public async Task StopAsync()
    {
        if (_module is not null) await _module.InvokeVoidAsync("stop");
    }

    // A web page can't open the browser's or the system's settings.
    public bool CanOpenSettings(SpeechRecognitionError error) => false;

    public Task OpenSettingsAsync(SpeechRecognitionError error) => Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("abort");
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private sealed record ListenResult(string[] Alternatives, string? Error, string? Detail);

    private sealed class PartialCallback(IProgress<string> partial)
    {
        [JSInvokable]
        public void Report(string text) => partial.Report(text);
    }
}
