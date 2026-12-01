using System.Security.Cryptography;
using System.Text;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Dictation;

/// <summary>
/// Names of the pregenerated audio files (tools/generate-audio). The name depends on the text and the speaker,
/// so editing a phrase or reassigning it to another character simply points to a new file.
/// </summary>
public static class DictationAudio
{
    public const string DefaultSpeaker = "narrator";

    public static string SpeakerOf(DictationPhrase phrase) => phrase.Speaker ?? DefaultSpeaker;

    public static string FileName(DictationPhrase phrase) => FileName(phrase.Text, SpeakerOf(phrase));

    public static string FileName(string text, string speaker)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{speaker.Trim().ToLowerInvariant()}|{text.Trim()}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8)) + ".mp3";
    }
}
