using System.Globalization;
using System.Text;
using Libreglot.Application.Dictation;

namespace Libreglot.Application.Speaking;

/// <param name="Sound">Normalized spoken form ("fifteen", "two").</param>
/// <param name="Word">Index of the written word it comes from.</param>
internal readonly record struct SpokenToken(string Sound, int Word);

/// <summary>
/// Turns written words into what is actually pronounced, so text that sounds the same compares as equal:
/// no punctuation, case or accents, numbers as words ("382" → "three hundred eighty two", "1975" → "nineteen seventy five"),
/// hyphenated words split ("dix-neuf" → "dix neuf") and homophones folded to one spelling ("too" → "two").
/// </summary>
internal static class SpokenText
{
    public static List<SpokenToken> Tokens(IReadOnlyList<string> words, string lang)
    {
        var tokens = new List<SpokenToken>();
        for (var i = 0; i < words.Count; i++)
        {
            foreach (var sound in Sounds(words[i], lang))
                tokens.Add(new SpokenToken(sound, i));
        }
        return tokens;
    }

    private static IEnumerable<string> Sounds(string word, string lang)
    {
        var folded = Fold(word);
        foreach (var part in folded.Split(['-', '–', '/', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var sound in PartSounds(part, lang))
                yield return Homophones.Canonical(sound, lang);
        }
    }

    private static IEnumerable<string> PartSounds(string part, string lang)
    {
        // "B&B" → "b and b"; a lone "&" → "and".
        if (part.Contains('&'))
        {
            var pieces = part.Split('&');
            for (var i = 0; i < pieces.Length; i++)
            {
                if (i > 0) yield return lang == "fr" ? "et" : "and";
                foreach (var s in PartSounds(pieces[i], lang)) yield return s;
            }
            yield break;
        }

        var core = Trim(part);
        if (core.Length == 0) yield break;

        // Leading digits are said as a number; letters after them stick to its last word ("2000s" → "two thousands").
        var digits = core.TakeWhile(c => char.IsDigit(c) || c is ',' or '.').ToArray();
        var number = new string(digits).Replace(",", "").Replace(".", "");
        if (number.Length > 0 && long.TryParse(number, out var value) && number.Length <= 12)
        {
            var spoken = NumberWords.Say(value, lang, isYearCandidate: number.Length == 4).ToList();
            var suffix = core[digits.Length..];
            if (suffix == "%")
            {
                spoken.AddRange(lang == "fr" ? new[] { "pour", "cent" } : ["percent"]);
                suffix = "";
            }
            if (suffix.Length > 0 && suffix.All(char.IsLetter) && !IsOrdinalSuffix(suffix, lang)) spoken[^1] += suffix;
            foreach (var s in spoken) yield return s;
            yield break;
        }

        yield return core;
    }

    private static bool IsOrdinalSuffix(string suffix, string lang) =>
        lang == "en" ? suffix is "st" or "nd" or "rd" or "th" : suffix is "e" or "er" or "re" or "eme";

    /// <summary>Lowercase, without accents, with straight apostrophes.</summary>
    private static string Fold(string word)
    {
        var decomposed = new string(word.Select(DictationText.Fold).ToArray()).Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Removes punctuation around the word but keeps inner apostrophes ("don't", "j'ai").</summary>
    private static string Trim(string part)
    {
        var kept = new string(part.Where(c => char.IsLetterOrDigit(c) || c is '\'' or '%' or ',' or '.').ToArray());
        kept = kept.Trim('\'');
        // Periods and commas only matter inside numbers ("1,000", "2.5").
        var sb = new StringBuilder(kept.Length);
        for (var i = 0; i < kept.Length; i++)
        {
            var c = kept[i];
            if (c is ',' or '.')
            {
                var between = i > 0 && i < kept.Length - 1 && char.IsDigit(kept[i - 1]) && char.IsDigit(kept[i + 1]);
                if (!between) continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>Cardinal numbers as words, the way a speech recognizer would write them out.</summary>
internal static class NumberWords
{
    private static readonly string[] EnOnes =
        ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
         "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"];
    private static readonly string[] EnTens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    private static readonly string[] FrOnes =
        ["zero", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix",
         "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix sept", "dix huit", "dix neuf"];
    private static readonly string[] FrTens = ["", "dix", "vingt", "trente", "quarante", "cinquante", "soixante"];

    public static IEnumerable<string> Say(long n, string lang, bool isYearCandidate) =>
        (lang == "fr" ? French(n) : English(n, isYearCandidate))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string English(long n, bool isYearCandidate)
    {
        // Years are said in pairs: 1975 → "nineteen seventy five", 2015 → "twenty fifteen"; 1900 → "nineteen hundred".
        if (isYearCandidate && n is >= 1100 and <= 2099 && !(n is >= 2000 and <= 2009) && n % 1000 != 0)
        {
            var high = n / 100;
            var low = n % 100;
            return low == 0 ? $"{English(high, false)} hundred"
                : low < 10 ? $"{English(high, false)} oh {English(low, false)}"
                : $"{English(high, false)} {English(low, false)}";
        }

        if (n < 20) return EnOnes[n];
        if (n < 100) return EnTens[n / 10] + (n % 10 == 0 ? "" : " " + EnOnes[n % 10]);
        if (n < 1000) return EnOnes[n / 100] + " hundred" + (n % 100 == 0 ? "" : " " + English(n % 100, false));

        foreach (var (size, name) in new[] { (1_000_000_000L, "billion"), (1_000_000L, "million"), (1_000L, "thousand") })
        {
            if (n >= size)
                return English(n / size, false) + " " + name + (n % size == 0 ? "" : " " + English(n % size, false));
        }
        return n.ToString(CultureInfo.InvariantCulture);
    }

    private static string French(long n)
    {
        if (n < 20) return FrOnes[n];
        if (n < 70)
        {
            var tens = FrTens[n / 10];
            var ones = n % 10;
            return ones == 0 ? tens : ones == 1 ? $"{tens} et un" : $"{tens} {FrOnes[ones]}";
        }
        if (n < 80) return n == 71 ? "soixante et onze" : $"soixante {FrOnes[n - 60]}";
        if (n < 100) return n == 80 ? "quatre vingts" : $"quatre vingt {FrOnes[n - 80]}";
        if (n < 1000)
        {
            var hundreds = n / 100;
            var rest = n % 100;
            var head = hundreds == 1 ? "cent" : $"{FrOnes[hundreds]} cent{(rest == 0 ? "s" : "")}";
            return rest == 0 ? head : $"{head} {French(rest)}";
        }

        foreach (var (size, name) in new[] { (1_000_000_000L, "milliard"), (1_000_000L, "million") })
        {
            if (n >= size)
            {
                var count = n / size;
                var head = $"{French(count)} {name}{(count > 1 ? "s" : "")}";
                return n % size == 0 ? head : $"{head} {French(n % size)}";
            }
        }

        var thousands = n / 1000;
        var tail = n % 1000;
        var thousandsHead = thousands == 1 ? "mille" : $"{French(thousands)} mille";
        return tail == 0 ? thousandsHead : $"{thousandsHead} {French(tail)}";
    }
}

/// <summary>Words that sound the same; recognizers pick either spelling, so they count as equal.</summary>
internal static class Homophones
{
    private static readonly Dictionary<string, Dictionary<string, string>> ByLanguage = new()
    {
        ["en"] = Build(
            ["two", "to", "too"], ["four", "for"], ["there", "their", "they're"], ["your", "you're"], ["its", "it's"],
            ["know", "no"], ["right", "write"], ["here", "hear"], ["by", "buy", "bye"], ["see", "sea"], ["eight", "ate"],
            ["one", "won"], ["new", "knew"], ["hour", "our"], ["where", "wear"], ["whether", "weather"], ["week", "weak"],
            ["meet", "meat"], ["son", "sun"], ["i", "eye"], ["be", "bee"], ["way", "weigh"], ["whole", "hole"],
            ["peace", "piece"], ["through", "threw"], ["okay", "ok"], ["mr", "mister"], ["mrs", "missus"], ["dr", "doctor"],
            ["st", "street"], ["ave", "avenue"]),
        ["fr"] = Build(
            ["a", "as"], ["ou", "où"], ["et", "est", "es"], ["c'est", "s'est", "ces", "ses"], ["son", "sont"],
            ["on", "ont"], ["mais", "mes", "met", "mets"], ["sans", "cent", "sang"], ["vin", "vingt"],
            ["ce", "se"], ["quand", "qu'en", "quant"], ["peu", "peut", "peux"], ["vers", "verre", "vert", "ver"],
            ["mer", "mere", "maire"], ["m", "monsieur"], ["mme", "madame"], ["mlle", "mademoiselle"])
    };

    public static string Canonical(string word, string lang) =>
        ByLanguage.TryGetValue(lang, out var map) && map.TryGetValue(word, out var canonical) ? canonical : word;

    private static Dictionary<string, string> Build(params string[][] groups)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            foreach (var word in group) map[Strip(word)] = Strip(group[0]);
        }
        return map;
    }

    private static string Strip(string word) =>
        new string(word.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != '.')
            .ToArray()).Normalize(NormalizationForm.FormC);
}
