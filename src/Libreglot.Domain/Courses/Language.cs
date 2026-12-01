namespace Libreglot.Domain.Courses;

/// <summary>A language as shown to the learner of a course.</summary>
/// <param name="Code">ISO 639-1 code, e.g. "en", "es", "ja".</param>
/// <param name="Name">Display name written in the course's native language, e.g. "Inglés".</param>
/// <param name="SpeechLocale">BCP 47 locale used for text-to-speech, e.g. "en-US".</param>
public sealed record Language
{
    public Language(string code, string name, string speechLocale)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Code = code.Trim().ToLowerInvariant();
        Name = name.Trim();
        SpeechLocale = string.IsNullOrWhiteSpace(speechLocale) ? Code : speechLocale.Trim();
    }

    public string Code { get; }
    public string Name { get; }
    public string SpeechLocale { get; }
}
