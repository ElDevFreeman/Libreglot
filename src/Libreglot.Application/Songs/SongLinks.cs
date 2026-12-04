using System.Text.RegularExpressions;

namespace Libreglot.Application.Songs;

public enum SongLinkKind
{
    /// <summary>Not a link: a song name to search for.</summary>
    Search,
    YouTube,
    Spotify
}

public sealed record SongLink(SongLinkKind Kind, string Value);

/// <summary>Understands what the learner pasted: a YouTube or Spotify link, or the name of a song.</summary>
public static partial class SongLinks
{
    public static SongLink Parse(string? input)
    {
        var text = (input ?? "").Trim();
        if (YouTube().Match(text) is { Success: true } yt) return new SongLink(SongLinkKind.YouTube, yt.Groups["id"].Value);
        if (Spotify().Match(text) is { Success: true } sp) return new SongLink(SongLinkKind.Spotify, sp.Groups["id"].Value);
        return new SongLink(SongLinkKind.Search, text);
    }

    /// <summary>
    /// Turns a video title into a lyrics search: "The Beatles - Let It Be (Official Video) [4K]" → "The Beatles Let It Be".
    /// </summary>
    public static string CleanTitle(string title)
    {
        var t = Brackets().Replace(title, " ");
        t = Noise().Replace(t, " ");
        t = Featuring().Replace(t, " ");
        t = Separators().Replace(t, " ");
        return Spaces().Replace(t, " ").Trim();
    }

    [GeneratedRegex(@"(?:youtube\.com/(?:watch\?(?:.*&)?v=|shorts/|embed/|live/)|youtu\.be/)(?<id>[\w-]{11})", RegexOptions.IgnoreCase)]
    private static partial Regex YouTube();

    [GeneratedRegex(@"open\.spotify\.com/(?:intl-[\w-]+/)?track/(?<id>[A-Za-z0-9]{22})", RegexOptions.IgnoreCase)]
    private static partial Regex Spotify();

    [GeneratedRegex(@"[\(\[\{][^\)\]\}]*[\)\]\}]")]
    internal static partial Regex Brackets();

    [GeneratedRegex(@"\b(official\s+(music\s+)?video|official\s+audio|lyric(s)?\s+video|lyrics?|letra|video\s+oficial|audio\s+oficial|remaster(ed)?(\s+\d{4})?|\d{4}\s+remaster(ed)?|hd|4k|mv)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Noise();

    [GeneratedRegex(@"\b(ft\.?|feat\.?|featuring)\s.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Featuring();

    [GeneratedRegex(@"[-–—|:•·""“”]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
