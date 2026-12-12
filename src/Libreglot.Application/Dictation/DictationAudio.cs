using Libreglot.Application.Audio;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Dictation;

/// <summary>
/// Names of the pregenerated audio files (tools/generate-audio). The name depends on the text and the speaker,
/// so editing a phrase or reassigning it to another character simply points to a new file. See <see cref="CourseAudio"/>.
/// </summary>
public static class DictationAudio
{
    public const string DefaultSpeaker = CourseAudio.Narrator;

    public static string SpeakerOf(DictationPhrase phrase) => phrase.Speaker ?? DefaultSpeaker;

    public static string FileName(DictationPhrase phrase) => FileName(phrase.Text, SpeakerOf(phrase));

    /// <summary>An empty speaker is the narrator.</summary>
    public static string FileName(string text, string? speaker) => CourseAudio.FileName(text, speaker);
}
