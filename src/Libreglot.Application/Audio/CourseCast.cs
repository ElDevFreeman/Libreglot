using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Audio;

/// <summary>
/// Who talks in a course: the characters' display names (course.json "speakers") and the gender of every voice, minor
/// roles included (course.json "genders"). Turns the labels of the lessons' dialogue ("Mr. Whitfield", "Narrador
/// (vendedora)") into speaker ids ("whitfield", "vendedora"), the keys of the voices of tools/generate-audio.
/// </summary>
public sealed partial class CourseCast
{
    private static readonly HashSet<string> NarratorLabels = ["narrator", "narrador", "narratrice", "all", "everyone", "todos", "tous"];

    private readonly Dictionary<string, string> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VoiceGender> _genders = new(StringComparer.OrdinalIgnoreCase);

    public CourseCast(IReadOnlyDictionary<string, string>? names, IReadOnlyDictionary<string, VoiceGender>? genders)
    {
        var characters = new List<string>();
        foreach (var (id, name) in names ?? new Dictionary<string, string>())
        {
            var key = id.Trim().ToLowerInvariant();
            characters.Add(key);
            _byName[Fold(name)] = key;
            _byName.TryAdd(Fold(key), key);
        }
        Characters = characters;
        foreach (var (id, gender) in genders ?? new Dictionary<string, VoiceGender>()) _genders[id.Trim()] = gender;
    }

    public static CourseCast Empty { get; } = new(null, null);

    /// <summary>Ids of the named characters.</summary>
    public IReadOnlyList<string> Characters { get; }

    /// <summary>"Sofía" → "sofia", "Carmen (on screen)" → "carmen", "Narrador (vendedora)" → "vendedora", "Call handler" → "call-handler".</summary>
    public string SpeakerId(string? label)
    {
        var text = (label ?? "").Trim();
        var narrated = NarratedRegex().Match(text);
        if (narrated.Success) return SpeakerId(narrated.Groups[1].Value);

        text = TrailingNoteRegex().Replace(text, "").Trim();
        var folded = Fold(text);
        if (folded == "" || NarratorLabels.Contains(folded)) return CourseAudio.Narrator;
        if (_byName.TryGetValue(folded, out var id)) return id;
        return NonAlphanumericRegex().Replace(folded, "-").Trim('-');
    }

    public VoiceGender GenderOf(string? speaker) =>
        speaker is not null && _genders.TryGetValue(speaker.Trim(), out var gender) ? gender : VoiceGender.Unknown;

    private static string Fold(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString().Trim();
    }

    [GeneratedRegex(@"^(?:narrador|narrator|narratrice)\s*\((.+)\)$", RegexOptions.IgnoreCase)]
    private static partial Regex NarratedRegex();

    [GeneratedRegex(@"\s*\([^()]*\)$")]
    private static partial Regex TrailingNoteRegex();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphanumericRegex();
}
