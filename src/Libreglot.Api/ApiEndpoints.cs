using System.Security.Claims;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;

namespace Libreglot.Api;

public static class ApiEndpoints
{
    /// <summary>Owner of an account's rows; the same as on the old server-rendered site.</summary>
    public static string Owner(ClaimsPrincipal user) =>
        "u:" + (user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Not signed in."));

    public static void MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/sync", async (SyncRequest request, ClaimsPrincipal user, ServerSync sync, CancellationToken ct) =>
            SyncValidation.Validate(request) is { } problem
                ? Results.ValidationProblem(new Dictionary<string, string[]> { ["changes"] = [problem] })
                : Results.Ok(await sync.SyncAsync(Owner(user), request, ct)))
            .RequireAuthorization()
            .RequireRateLimiting(RateLimits.Sync)
            .WithTags("Sync");
    }

    /// <summary>The music services don't allow calls from the browser (CORS), so the web app asks through the API.</summary>
    public static void MapMusicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/music").WithTags("Music").RequireRateLimiting(RateLimits.Music);

        group.MapGet("/lyrics", async (string q, IMusicLookup music, CancellationToken ct) =>
        {
            if (q.Length is 0 or > 200) return Results.Ok(Array.Empty<LyricsMatch>());
            try
            {
                return Results.Ok(await music.SearchLyricsAsync(q, ct));
            }
            catch (MusicUnavailableException)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        });

        group.MapGet("/lyrics/{id:long}", async (long id, IMusicLookup music, CancellationToken ct) =>
        {
            try
            {
                return await music.GetLyricsAsync(id, ct) is { } lyrics ? Results.Ok(lyrics) : Results.NotFound();
            }
            catch (MusicUnavailableException)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        });

        group.MapGet("/youtube/{videoId}", async (string videoId, IMusicLookup music, CancellationToken ct) =>
            IsId(videoId) && await music.GetYouTubeVideoAsync(videoId, ct) is { } video ? Results.Ok(video) : Results.NotFound());

        group.MapGet("/youtube", (string q, IMusicLookup music, CancellationToken ct) =>
            q.Length is 0 or > 200 ? Task.FromResult<IReadOnlyList<string>>([]) : music.FindYouTubeVideosAsync(q, ct));

        group.MapGet("/videos", (string q, IMusicLookup music, CancellationToken ct) =>
            q.Length is 0 or > 200 ? Task.FromResult<IReadOnlyList<VideoResult>>([]) : music.SearchYouTubeAsync(q, ct));

        group.MapGet("/captions/{videoId}", (string videoId, string lang, IMusicLookup music, CancellationToken ct) =>
            IsId(videoId) && lang.Length is > 0 and <= 10
                ? music.GetCaptionsAsync(videoId, lang, ct)
                : Task.FromResult<IReadOnlyList<CaptionWord>>([]));

        group.MapGet("/spotify/{trackId}", async (string trackId, IMusicLookup music, CancellationToken ct) =>
            IsId(trackId) && await music.GetSpotifyTrackAsync(trackId, ct) is { } name ? Results.Ok(name) : Results.NotFound());
    }

    private static bool IsId(string id) => id.Length is > 0 and <= 32 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
