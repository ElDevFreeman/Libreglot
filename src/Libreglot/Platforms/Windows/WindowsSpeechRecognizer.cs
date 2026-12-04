using Libreglot.Application.Abstractions;
using Windows.Devices.Enumeration;
using Windows.Globalization;
using Windows.Media.SpeechRecognition;
using WinRecognizer = Windows.Media.SpeechRecognition.SpeechRecognizer;

namespace Libreglot.WinUI;

/// <summary>
/// Speech recognition with Windows.Media.SpeechRecognition (the dictation grammar). It needs the speech pack of the
/// course's language and "Online speech recognition" turned on in Settings › Privacy › Speech.
/// </summary>
public sealed class WindowsSpeechRecognizer : ISpeechRecognizer
{
    private const uint PrivacyStatementDeclined = 0x80045509;
    private const uint AccessDenied = 0x80070005;

    private WinRecognizer? _active;
    private readonly DesktopDictation _offline = new();
    private bool _useOffline;

    public Task<SpeechRecognitionError?> CheckAvailabilityAsync(string locale, CancellationToken ct = default)
    {
        if (MicrophoneDenied()) return Task.FromResult<SpeechRecognitionError?>(SpeechRecognitionError.PermissionDenied);
        return Task.FromResult<SpeechRecognitionError?>(FindLanguage(locale) is null && !DesktopDictation.Supports(locale)
            ? SpeechRecognitionError.LanguageNotInstalled
            : null);
    }

    public async Task<IReadOnlyList<string>> ListenAsync(string locale, IProgress<string>? partial = null, CancellationToken ct = default)
    {
        if (MicrophoneDenied()) throw new SpeechRecognitionException(SpeechRecognitionError.PermissionDenied);
        if (_useOffline || FindLanguage(locale) is null && DesktopDictation.Supports(locale))
            return await _offline.ListenAsync(locale, partial, ct);
        try
        {
            return await ListenOnlineAsync(locale, partial, ct);
        }
        catch (SpeechRecognitionException ex) when (ex.Error is SpeechRecognitionError.Other or SpeechRecognitionError.Network or SpeechRecognitionError.OnlineRecognitionDisabled
                                                     && !ct.IsCancellationRequested && DesktopDictation.Supports(locale))
        {
            // The online dictation didn't answer (blocked network, service down, turned off): the offline engine
            // works without it, so keep using it for the rest of the session.
            _useOffline = true;
            return await _offline.ListenAsync(locale, partial, ct);
        }
    }

    private async Task<IReadOnlyList<string>> ListenOnlineAsync(string locale, IProgress<string>? partial, CancellationToken ct)
    {
        var language = FindLanguage(locale) ?? throw new SpeechRecognitionException(SpeechRecognitionError.LanguageNotInstalled);

        await StopAsync();

        WinRecognizer recognizer;
        try
        {
            recognizer = new WinRecognizer(language);
        }
        catch (Exception ex)
        {
            throw new SpeechRecognitionException(SpeechRecognitionError.LanguageNotInstalled, ex.Message, ex);
        }

        var hypothesis = "";
        try
        {
            recognizer.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(6);
            recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.2);
            recognizer.UIOptions.IsReadBackEnabled = false;
            recognizer.UIOptions.ShowConfirmation = false;
            recognizer.HypothesisGenerated += (_, e) =>
            {
                hypothesis = e.Hypothesis.Text;
                partial?.Report(hypothesis);
            };

            var compiled = await Run(() => recognizer.CompileConstraintsAsync().AsTask(ct));
            if (compiled.Status != SpeechRecognitionResultStatus.Success) throw new SpeechRecognitionException(Map(compiled.Status), $"CompileConstraints: {compiled.Status}");

            _active = recognizer;
            var result = await Run(() => recognizer.RecognizeAsync().AsTask(ct));

            switch (result.Status)
            {
                case SpeechRecognitionResultStatus.Success:
                    break;
                case SpeechRecognitionResultStatus.UserCanceled:
                case SpeechRecognitionResultStatus.TimeoutExceeded:
                case SpeechRecognitionResultStatus.PauseLimitExceeded:
                    // Stopped early or nothing more to hear: keep what was understood so far.
                    return Alternatives(result, hypothesis);
                default:
                    throw new SpeechRecognitionException(Map(result.Status), $"Recognize: {result.Status}");
            }

            return Alternatives(result, hypothesis);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // StopAsync cancelled the pending recognition.
            return string.IsNullOrWhiteSpace(hypothesis) ? Array.Empty<string>() : new[] { hypothesis };
        }
        finally
        {
            if (ReferenceEquals(_active, recognizer)) _active = null;
            recognizer.Dispose();
        }
    }

    public async Task StopAsync()
    {
        _offline.Stop();
        if (_active is not { } recognizer) return;
        try
        {
            if (recognizer.State != SpeechRecognizerState.Idle) await recognizer.StopRecognitionAsync();
        }
        catch (Exception)
        {
            // Already stopped.
        }
    }

    public bool CanOpenSettings(SpeechRecognitionError error) => SettingsUri(error) is not null;

    public async Task OpenSettingsAsync(SpeechRecognitionError error)
    {
        if (SettingsUri(error) is { } uri) await Launcher.Default.OpenAsync(uri);
    }

    private static Uri? SettingsUri(SpeechRecognitionError error) => error switch
    {
        SpeechRecognitionError.PermissionDenied or SpeechRecognitionError.NoMicrophone => new Uri("ms-settings:privacy-microphone"),
        SpeechRecognitionError.OnlineRecognitionDisabled => new Uri("ms-settings:privacy-speech"),
        SpeechRecognitionError.LanguageNotInstalled => new Uri("ms-settings:regionlanguage"),
        _ => null
    };

    private static async Task<T> Run<T>(Func<Task<T>> operation)
    {
        try
        {
            return await operation();
        }
        catch (Exception ex) when ((uint)ex.HResult == PrivacyStatementDeclined)
        {
            throw new SpeechRecognitionException(SpeechRecognitionError.OnlineRecognitionDisabled, ex.Message, ex);
        }
        catch (Exception ex) when ((uint)ex.HResult == AccessDenied || ex is UnauthorizedAccessException)
        {
            throw new SpeechRecognitionException(SpeechRecognitionError.PermissionDenied, ex.Message, ex);
        }
    }

    private static IReadOnlyList<string> Alternatives(SpeechRecognitionResult result, string hypothesis)
    {
        var texts = new List<string>();
        try
        {
            texts.AddRange(result.GetAlternates(5).Select(a => a.Text));
        }
        catch (Exception)
        {
            // No alternates for a cancelled result.
        }
        if (texts.Count == 0 && !string.IsNullOrWhiteSpace(result.Text)) texts.Add(result.Text);
        if (texts.Count == 0 && !string.IsNullOrWhiteSpace(hypothesis)) texts.Add(hypothesis);
        return texts.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList();
    }

    private static SpeechRecognitionError Map(SpeechRecognitionResultStatus status) => status switch
    {
        SpeechRecognitionResultStatus.TopicLanguageNotSupported or SpeechRecognitionResultStatus.GrammarLanguageMismatch
            => SpeechRecognitionError.LanguageNotInstalled,
        SpeechRecognitionResultStatus.MicrophoneUnavailable => SpeechRecognitionError.NoMicrophone,
        SpeechRecognitionResultStatus.NetworkFailure => SpeechRecognitionError.Network,
        _ => SpeechRecognitionError.Other
    };

    /// <summary>The installed dictation language for <paramref name="locale"/>: the same region if there is one, otherwise any region.</summary>
    private static Language? FindLanguage(string locale)
    {
        var installed = WinRecognizer.SupportedTopicLanguages;
        var code = locale.Split('-')[0];
        return installed.FirstOrDefault(l => string.Equals(l.LanguageTag, locale, StringComparison.OrdinalIgnoreCase))
               ?? installed.FirstOrDefault(l => l.LanguageTag.Split('-')[0].Equals(code, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MicrophoneDenied()
    {
        try
        {
            var status = DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.AudioCapture).CurrentStatus;
            return status is DeviceAccessStatus.DeniedByUser or DeviceAccessStatus.DeniedBySystem;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
