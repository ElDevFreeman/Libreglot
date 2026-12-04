using System.Speech.Recognition;
using Libreglot.Application.Abstractions;

namespace Libreglot.WinUI;

/// <summary>
/// Offline dictation with the desktop speech engine (System.Speech / SAPI). WindowsSpeechRecognizer falls back to it when
/// the online dictation of Windows.Media.SpeechRecognition doesn't answer, e.g. on networks that block Microsoft's
/// speech service. Less accurate, but it needs no internet.
/// </summary>
internal sealed class DesktopDictation
{
    private SpeechRecognitionEngine? _active;

    public static bool Supports(string locale) => FindRecognizer(locale) is not null;

    public async Task<IReadOnlyList<string>> ListenAsync(string locale, IProgress<string>? partial, CancellationToken ct)
    {
        var info = FindRecognizer(locale) ?? throw new SpeechRecognitionException(SpeechRecognitionError.LanguageNotInstalled);

        using var engine = new SpeechRecognitionEngine(info);
        engine.LoadGrammar(new DictationGrammar());
        try
        {
            engine.SetInputToDefaultAudioDevice();
        }
        catch (InvalidOperationException ex)
        {
            throw new SpeechRecognitionException(SpeechRecognitionError.NoMicrophone, ex.Message, ex);
        }
        engine.InitialSilenceTimeout = TimeSpan.FromSeconds(6);
        engine.EndSilenceTimeout = TimeSpan.FromSeconds(1.2);
        engine.BabbleTimeout = TimeSpan.FromSeconds(10);

        var done = new TaskCompletionSource<RecognitionResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hypothesis = "";
        engine.SpeechHypothesized += (_, e) =>
        {
            hypothesis = e.Result.Text;
            partial?.Report(hypothesis);
        };
        engine.RecognizeCompleted += (_, e) =>
        {
            if (e.Error is { } error) done.TrySetException(error);
            else done.TrySetResult(e.Result);
        };

        _active = engine;
        try
        {
            await using var cancel = ct.Register(engine.RecognizeAsyncCancel);
            engine.RecognizeAsync(RecognizeMode.Single);
            var result = await done.Task;
            ct.ThrowIfCancellationRequested();

            var texts = result is null
                ? new List<string>()
                : result.Alternates.Select(a => a.Text).Prepend(result.Text).ToList();
            if (texts.Count == 0 && !string.IsNullOrWhiteSpace(hypothesis)) texts.Add(hypothesis);
            return texts.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList();
        }
        finally
        {
            _active = null;
        }
    }

    public void Stop() => _active?.RecognizeAsyncStop();

    private static RecognizerInfo? FindRecognizer(string locale)
    {
        IReadOnlyList<RecognizerInfo> installed;
        try
        {
            installed = SpeechRecognitionEngine.InstalledRecognizers();
        }
        catch (Exception)
        {
            return null;
        }
        var code = locale.Split('-')[0];
        return installed.FirstOrDefault(r => string.Equals(r.Culture.Name, locale, StringComparison.OrdinalIgnoreCase))
               ?? installed.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName.Equals(code, StringComparison.OrdinalIgnoreCase));
    }
}
