using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Audio;

/// <summary>
/// Guesses the gender of a system voice from its name ("Microsoft Zira", "Google UK English Male", "Thomas"), so the
/// fallback voice can match the character. Keep in sync with the lists of speech.js.
/// </summary>
public static class VoiceNames
{
    private static readonly HashSet<string> Female =
    [
        "female", "woman", "femme", "femenina", "mujer",
        "zira", "aria", "jenny", "michelle", "ana", "sara", "emma", "ava", "libby", "sonia", "maisie", "hazel", "susan",
        "linda", "heera", "neerja", "catherine", "natasha", "clara", "denise", "eloise", "julie", "hortense", "brigitte",
        "vivienne", "celeste", "coralie", "jacqueline", "josephine", "yvette", "amelie", "audrey", "aurelie", "marie",
        "samantha", "victoria", "karen", "moira", "tessa", "fiona", "serena", "allison", "kate", "susie", "veena",
        "monica", "paulina", "helena", "laura", "sabina", "dalia", "elvira", "elena", "salome", "jessica", "nancy",
        "amber", "ashley", "cora", "elizabeth", "sonia", "flo", "sandy", "shelley", "grandma"
    ];

    private static readonly HashSet<string> Male =
    [
        "male", "man", "homme", "masculina", "hombre",
        "david", "mark", "guy", "eric", "christopher", "roger", "steffan", "brian", "andrew", "ryan", "thomas", "george",
        "james", "william", "liam", "daniel", "alex", "fred", "oliver", "arthur", "rishi", "aaron", "gordon", "henri",
        "paul", "claude", "remy", "jerome", "alain", "nicolas", "jorge", "diego", "raul", "pablo", "juan", "alvaro",
        "gerardo", "jacob", "davis", "tony", "jason", "brandon", "eddy", "reed", "rocko", "grandpa", "albert", "ralph",
        "maurice", "yves", "fabrice", "antoine"
    ];

    public static VoiceGender GenderOf(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return VoiceGender.Unknown;
        var words = Words(name);
        if (words.Any(Female.Contains)) return VoiceGender.Female;
        if (words.Any(Male.Contains)) return VoiceGender.Male;
        return VoiceGender.Unknown;
    }

    private static IEnumerable<string> Words(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetter(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
