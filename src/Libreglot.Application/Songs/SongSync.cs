using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Songs;

/// <summary>
/// Lines the lyrics up with a video using its captions (often auto-generated, so with mistakes): the first words of
/// each line are looked for among the captioned words, and the shift most lines agree on is the video's offset
/// (an intro, a longer version). The captions only give the timing; the lyrics stay the ones the learner chose.
/// </summary>
public static class SongSync
{
    private const double Window = 2;
    private const int MinAgreeing = 3;

    /// <summary>Seconds to add to the lyrics' times to match the video, or null when the captions don't tell.</summary>
    public static double? Offset(IReadOnlyList<LyricLine> lines, IReadOnlyList<CaptionWord> captions)
    {
        var words = captions.Select(c => (Word: Normalize(c.Text), c.Start)).Where(c => c.Word.Length > 0).ToList();
        var shifts = new List<double>();
        foreach (var line in lines)
        {
            var first = Words(line.Text).Take(2).ToArray();
            if (first.Length < 2) continue;
            for (var i = 0; i + 1 < words.Count; i++)
                if (words[i].Word == first[0] && words[i + 1].Word == first[1])
                    shifts.Add(words[i].Start - line.Start);
        }
        if (shifts.Count < MinAgreeing) return null;

        // Repeated lines (the chorus) also match elsewhere; those shifts scatter, the right one piles up.
        shifts.Sort();
        var (from, count) = (0, 0);
        for (int i = 0, j = 0; i < shifts.Count; i++)
        {
            while (shifts[i] - shifts[j] > Window) j++;
            if (i - j + 1 > count) (from, count) = (j, i - j + 1);
        }
        if (count < MinAgreeing) return null;
        return Math.Round(shifts[from + count / 2], 2);
    }

    private static IEnumerable<string> Words(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(w => w.Length > 0);

    private static string Normalize(string word) =>
        new string(word.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
}
