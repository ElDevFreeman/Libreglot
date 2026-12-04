using System.Globalization;
using CommunityToolkit.Maui.Media;
using Libreglot.Application.Abstractions;

namespace Libreglot.Services;

/// <summary>Speech recognition on Android, iOS and Mac through the .NET MAUI Community Toolkit (the OS recognizer).</summary>
public sealed class MauiSpeechRecognizer : ISpeechRecognizer
{
    private static ISpeechToText Engine => SpeechToText.Default;

    public Task<SpeechRecognitionError?> CheckAvailabilityAsync(string locale, CancellationToken ct = default) =>
        Task.FromResult<SpeechRecognitionError?>(null);

    public async Task<IReadOnlyList<string>> ListenAsync(string locale, IProgress<string>? partial = null, CancellationToken ct = default)
    {
        bool granted;
        try
        {
            granted = await Engine.RequestPermissions(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new SpeechRecognitionException(SpeechRecognitionError.PermissionDenied, ex.Message, ex);
        }
        if (!granted) throw new SpeechRecognitionException(SpeechRecognitionError.PermissionDenied);

        var done = new TaskCompletionSource<SpeechToTextResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var heard = "";

        void OnUpdated(object? sender, SpeechToTextRecognitionResultUpdatedEventArgs e)
        {
            heard = e.RecognitionResult;
            partial?.Report(heard);
        }

        void OnCompleted(object? sender, SpeechToTextRecognitionResultCompletedEventArgs e) => done.TrySetResult(e.RecognitionResult);

        Engine.RecognitionResultUpdated += OnUpdated;
        Engine.RecognitionResultCompleted += OnCompleted;
        try
        {
            await using var cancel = ct.Register(() => _ = Engine.StopListenAsync(CancellationToken.None));
            try
            {
                await Engine.StartListenAsync(new SpeechToTextOptions
                {
                    Culture = CultureInfo.GetCultureInfo(locale),
                    ShouldReportPartialResults = partial is not null,
                    AutoStopSilenceTimeout = TimeSpan.FromSeconds(1.5)
                }, ct);
            }
            catch (FeatureNotSupportedException ex)
            {
                throw new SpeechRecognitionException(SpeechRecognitionError.NotSupported, ex.Message, ex);
            }
            catch (PermissionException ex)
            {
                throw new SpeechRecognitionException(SpeechRecognitionError.PermissionDenied, ex.Message, ex);
            }

            var result = await done.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);
            ct.ThrowIfCancellationRequested();

            var text = result.IsSuccessful || result.Exception is TaskCanceledException ? result.Text ?? heard : null;
            if (text is null)
            {
                // Android reports "no match" and "speech timeout" as errors: nothing was understood.
                if (result.Exception?.Message.Contains("NoMatch", StringComparison.OrdinalIgnoreCase) == true
                    || result.Exception?.Message.Contains("SpeechTimeout", StringComparison.OrdinalIgnoreCase) == true)
                    return [];
                if (result.Exception?.Message.Contains("Network", StringComparison.OrdinalIgnoreCase) == true)
                    throw new SpeechRecognitionException(SpeechRecognitionError.Network, result.Exception.Message, result.Exception);
                if (result.Exception?.Message.Contains("Language", StringComparison.OrdinalIgnoreCase) == true)
                    throw new SpeechRecognitionException(SpeechRecognitionError.LanguageNotInstalled, result.Exception.Message, result.Exception);
                throw new SpeechRecognitionException(SpeechRecognitionError.Other, result.Exception?.Message, result.Exception);
            }

            return string.IsNullOrWhiteSpace(text) ? [] : [text.Trim()];
        }
        catch (TimeoutException)
        {
            await Engine.StopListenAsync(CancellationToken.None);
            return string.IsNullOrWhiteSpace(heard) ? [] : [heard.Trim()];
        }
        finally
        {
            Engine.RecognitionResultUpdated -= OnUpdated;
            Engine.RecognitionResultCompleted -= OnCompleted;
        }
    }

    public Task StopAsync() => Engine.StopListenAsync(CancellationToken.None);

    public bool CanOpenSettings(SpeechRecognitionError error) => error is SpeechRecognitionError.PermissionDenied;

    public Task OpenSettingsAsync(SpeechRecognitionError error)
    {
        AppInfo.Current.ShowSettingsUI();
        return Task.CompletedTask;
    }
}
