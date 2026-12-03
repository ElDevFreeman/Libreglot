using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;

namespace Libreglot.Application.Songs;

/// <summary>
/// Guesses which uploads usually play with fewer ads: lyric videos, audio-only uploads and YouTube's auto-generated
/// "Artist - Topic" channels, unlike official music videos (VEVO), which labels monetize the most.
/// </summary>
public static partial class VideoAds
{
    public static bool FewerAds(VideoResult video) =>
        !Official().IsMatch(video.Title + " " + video.Channel)
        && (video.Channel.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase) || Lyrics().IsMatch(video.Title));

    /// <summary>The ones with fewer ads first; otherwise YouTube's order (by relevance) stays.</summary>
    public static IReadOnlyList<VideoResult> FewerAdsFirst(IReadOnlyList<VideoResult> videos) =>
        videos.OrderBy(v => FewerAds(v) ? 0 : 1).ToList();

    [GeneratedRegex(@"\b(lyrics?|letra|audio)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Lyrics();

    [GeneratedRegex(@"vevo|official (music )?video|video oficial", RegexOptions.IgnoreCase)]
    private static partial Regex Official();
}
