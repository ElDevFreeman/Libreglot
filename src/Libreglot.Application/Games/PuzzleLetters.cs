using System.Globalization;
using System.Text;

namespace Libreglot.Application.Games;

/// <summary>Letters of the word puzzles: uppercase and without accents, so "é" is typed or found as "E".</summary>
public static class PuzzleLetters
{
    /// <summary>"Enchanté" → "ENCHANTE", "sœur" → "SOEUR".</summary>
    public static string Fold(string text)
    {
        var decomposed = text.Replace("œ", "oe").Replace("Œ", "OE").Replace("æ", "ae").Replace("Æ", "AE")
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToUpperInvariant(c));
        return sb.ToString();
    }

    public static bool IsPlain(string letters) => letters.Length > 0 && letters.All(c => c is >= 'A' and <= 'Z');

    /// <summary>Whether a typed letter matches the letter of the solution, ignoring case and accents.</summary>
    public static bool Same(char expected, char typed) => Fold(expected.ToString()) == Fold(typed.ToString());
}
