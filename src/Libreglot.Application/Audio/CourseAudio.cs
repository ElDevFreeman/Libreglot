using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Audio;

/// <summary>A line to be heard: who says it (speaker id), what is read aloud, its pregenerated file and the voice gender.</summary>
public sealed record LineAudio(string Speaker, string Text, string FileName, VoiceGender Gender);

/// <summary>
/// The pregenerated course audio (tools/generate-audio): dictation phrases, course sentences and lesson dialogue lines.
/// The generator and the app name the files with the same rules, so a file is found when it exists and the system voice
/// reads the line otherwise.
/// </summary>
public static partial class CourseAudio
{
    public const string Narrator = "narrator";

    /// <summary>"{hash of speaker + text}.mp3". Lines without a speaker are the narrator's.</summary>
    public static string FileName(string text, string? speaker)
    {
        var who = string.IsNullOrWhiteSpace(speaker) ? Narrator : speaker.Trim().ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{who}|{text.Trim()}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8)) + ".mp3";
    }

    /// <summary>Path of a course's audio file, relative to the app root.</summary>
    public static string Url(string courseId, string fileName) => $"_content/Libreglot.Shared/audio/{courseId}/{fileName}";

    /// <summary>What is read aloud: the text without its stage directions ("(sonríe) Hi." → "Hi.").</summary>
    public static string SpokenText(string text)
    {
        var spoken = SpacesRegex().Replace(ParenthesesRegex().Replace(text, " "), " ").Trim();
        spoken = SpaceBeforePunctuationRegex().Replace(spoken, "$1");
        return spoken.Any(char.IsLetterOrDigit) ? spoken : text.Trim();
    }

    /// <summary>
    /// Course sentences have no character of their own: each one gets one of the characters (or the narrator), always the
    /// same for the same text, so a dictation session doesn't sound like a single voice.
    /// </summary>
    public static string SentenceSpeaker(string text, IEnumerable<string> characters)
    {
        var voices = characters.Select(c => c.Trim().ToLowerInvariant()).Where(c => c != "").Append(Narrator)
            .Distinct().Order(StringComparer.Ordinal).ToList();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.Trim()));
        return voices[(int)(BitConverter.ToUInt32(hash, 0) % (uint)voices.Count)];
    }

    public static LineAudio ForDictation(DictationPhrase phrase, bool fromSentences, CourseCast cast)
    {
        var speaker = fromSentences ? SentenceSpeaker(phrase.Text, cast.Characters) : phrase.Speaker ?? Narrator;
        return new LineAudio(speaker, phrase.Text, FileName(phrase.Text, speaker), cast.GenderOf(speaker));
    }

    /// <summary>Audio of a dialogue line of a lesson; <c>null</c> when there is nothing to say ("…").</summary>
    public static LineAudio? ForDialogue(DialogueLine line, CourseCast cast)
    {
        var text = SpokenText(line.Text);
        if (!text.Any(char.IsLetterOrDigit)) return null;
        var speaker = cast.SpeakerId(line.Speaker);
        return new LineAudio(speaker, text, FileName(text, speaker), cast.GenderOf(speaker));
    }

    /// <summary>Plays the pregenerated file of the line; without it, the system voice reads it with the speaker's gender.</summary>
    /// <param name="speechRate">Rate for the system voice (defaults to <paramref name="rate"/>).</param>
    public static async Task PlayAsync(IAudioPlayer audio, ISpeechService speech, string courseId, string locale, LineAudio line,
        double rate = 1.0, double? speechRate = null, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (!await audio.TryPlayAsync(Url(courseId, line.FileName), rate, progress, ct))
            await speech.SpeakAsync(line.Text, locale, speechRate ?? rate, progress, line.Gender, ct);
    }

    [GeneratedRegex(@"\s*\([^()]*\)\s*")]
    private static partial Regex ParenthesesRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"\s+([,.!?;:])")]
    private static partial Regex SpaceBeforePunctuationRegex();
}
