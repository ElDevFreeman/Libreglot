using System.Security.Claims;
using Libreglot.Application.Abstractions;
using Microsoft.AspNetCore.Components.Authorization;

namespace Libreglot.Web.Accounts;

/// <summary>
/// Owners of progress on the web: <c>u:{id}</c> for accounts, <c>g:{id}</c> for guests. A guest gets an id in a
/// long-lived cookie on the first visit (see <see cref="UseGuests"/>), so they can practice without signing up;
/// when they sign in, their progress moves to the account.
/// </summary>
public static class Owners
{
    public const string GuestClaim = "libreglot:guest";
    public const string GuestCookie = "libreglot.guest";

    public static string Account(string userId) => "u:" + userId;
    public static string Guest(string guestId) => "g:" + guestId;

    public static string? Of(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && user.FindFirstValue(ClaimTypes.NameIdentifier) is { } id ? Account(id)
        : user.FindFirstValue(GuestClaim) is { } guest ? Guest(guest)
        : null;

    /// <summary>Adds the guest identity to unauthenticated requests (including the Blazor circuit's connection).</summary>
    public static IApplicationBuilder UseGuests(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            if (!(context.Request.Cookies.TryGetValue(GuestCookie, out var guest) && Guid.TryParse(guest, out _)))
            {
                guest = Guid.NewGuid().ToString();
                context.Response.Cookies.Append(GuestCookie, guest, new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    MaxAge = TimeSpan.FromDays(400)
                });
            }
            context.User.AddIdentity(new ClaimsIdentity([new Claim(GuestClaim, guest!)]));
        }
        await next();
    });
}

internal sealed class WebUserContext(AuthenticationStateProvider auth) : IUserContext
{
    public async ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default) =>
        Owners.Of((await auth.GetAuthenticationStateAsync()).User)
        ?? throw new InvalidOperationException("The request has neither an account nor a guest id.");
}
