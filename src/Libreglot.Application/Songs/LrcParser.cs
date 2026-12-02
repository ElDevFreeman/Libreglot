using System.Globalization;
using System.Text.RegularExpressions;

namespace Libreglot.Application.Songs;

/// <param name="Start">When the line starts to be sung, in seconds.</param>
/// <param name="End">When the next line (or a pause) starts; null for the last line.</param>
public sealed record LyricLine(int Index, double Start, double? End, string Text);

/// <summary>Reads LRC lyrics (<c>[01:02.50] line</c>), the time-synced format LRCLIB returns.</summary>
public static partial class LrcParser
{
    public static IReadOnlyList<LyricLine> Parse(string? lrc)
    {
        var stamped = new List<(double Time, string Text)>();
        foreach (var raw in (lrc ?? "").Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var stamps = Stamp().Matches(line);
            if (stamps.Count == 0) continue;
            // A line can carry several times when it repeats ("[00:12.00][01:30.00] chorus").
            var text = Stamp().Replace(line, "").Trim();
            foreach (Match m in stamps)
            {
                var seconds = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60
                              + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                stamped.Add((seconds, text));
            }
        }

        stamped.Sort((a, b) => a.Time.CompareTo(b.Time));
        var lines = new List<LyricLine>();
        for (var i = 0; i < stamped.Count; i++)
        {
            // Empty lines are instrumental breaks: they end the previous line but are not exercises.
            if (!HasWords(stamped[i].Text)) continue;
            double? end = i + 1 < stamped.Count ? stamped[i + 1].Time : null;
            lines.Add(new LyricLine(lines.Count, stamped[i].Time, end, stamped[i].Text));
        }

        return lines;
    }

    public static bool HasWords(string text) => text.Any(char.IsLetterOrDigit);

    [GeneratedRegex(@"\[(\d{1,3}):(\d{1,2}(?:\.\d{1,3})?)\]")]
    private static partial Regex Stamp();
}
