using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Libreglot.Api;

/// <summary>Keeps one client from exhausting the free database and the music services' goodwill.</summary>
public static class RateLimits
{
    public const string Sync = "sync";
    public const string Music = "music";
    public const string Account = "account";

    public static IServiceCollection AddLibreglotRateLimits(this IServiceCollection services) => services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.AddPolicy(Sync, http => Window(http, 60));
        o.AddPolicy(Music, http => Window(http, 30));
        o.AddPolicy(Account, http => Window(http, 10));
    });

    private static RateLimitPartition<string> Window(HttpContext http, int perMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.User.Identity?.Name ?? http.Connection.RemoteIpAddress?.ToString() ?? "",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
}
