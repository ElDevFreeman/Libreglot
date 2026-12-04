using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Songs;

/// <summary>
/// Tells whether some lyrics are the song a video plays. The length alone isn't enough: two songs by the same
/// artist often last about the same, so the name of the song has to be in the video's title too.
/// </summary>
public static class SongMatch
{
    // Words that join artists ("Naughty Boy x Mike Posner"), not part of a song's name.
    private static readonly HashSet<string> Joiners = ["x", "feat", "ft", "featuring", "and", "y", "with", "con", "vs"];

    /// <summary>The same song and as long as the video: the lyrics' times fit it.</summary>
    public static bool Fits(VideoResult video, LyricsMatch match) =>
        SameSong(video, match) && SongService.SameLength(video, match.DurationSeconds);

    /// <summary>
    /// Every word of the song's name is in the video's title or channel. LRCLIB titles may carry the artists
    /// ("Live Before I Die - Naughty Boy x Mike Posner"), so any part between dashes that isn't only artists counts.
    /// </summary>
    public static bool SameSong(VideoResult video, LyricsMatch match)
    {
        var seen = Words(video.Title + " " + video.Channel).ToHashSet();
        var artists = Words(match.Artist).ToHashSet();
        var title = SongLinks.Brackets().Replace(match.Title, " ");
        var names = title.Split([" - ", " – ", " — "], StringSplitOptions.RemoveEmptyEntries)
            .Select(Words)
            .Where(words => words.Any(w => !artists.Contains(w) && !Joiners.Contains(w)))
            .ToList();
        return names.Count > 0 && names.Any(words => words.All(seen.Contains));
    }

    private static List<string> Words(string text)
    {
        var plain = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            // "Don't" and "dont" are the same word.
            if (c is '\'' or '’') continue;
            plain.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    }
}
