using System.Security.Claims;
using Libreglot.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Libreglot.Web.Accounts;

/// <summary>Sign-in, sign-up and sign-out are plain form posts: cookies can only be set on a real HTTP response.</summary>
public static class AccountEndpoints
{
    public const string GoogleScheme = "Google";

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account");

        group.MapPost("/login", async ([FromForm] string email, [FromForm] string password, [FromForm] string? returnUrl,
            SignInManager<IdentityUser> signIn, HttpContext http) =>
        {
            var user = await signIn.UserManager.FindByEmailAsync(email.Trim());
            if (user is null) return Back("/account/login", "credentials", returnUrl, email);

            var result = await signIn.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true);
            if (result.IsLockedOut) return Back("/account/login", "locked", returnUrl, email);
            if (!result.Succeeded) return Back("/account/login", "credentials", returnUrl, email);

            await AdoptGuestAsync(http, user);
            return Results.LocalRedirect(Safe(returnUrl));
        });

        group.MapPost("/register", async ([FromForm] string email, [FromForm] string password, [FromForm] string confirm,
            [FromForm] string? returnUrl, SignInManager<IdentityUser> signIn, HttpContext http) =>
        {
            email = email.Trim();
            if (password != confirm) return Back("/account/register", "mismatch", returnUrl, email);

            var user = new IdentityUser { UserName = email, Email = email };
            var created = await signIn.UserManager.CreateAsync(user, password);
            if (!created.Succeeded)
                return Back("/account/register", created.Errors.FirstOrDefault()?.Code ?? "unknown", returnUrl, email);

            await signIn.SignInAsync(user, isPersistent: true);
            await AdoptGuestAsync(http, user);
            return Results.LocalRedirect(Safe(returnUrl));
        });

        group.MapPost("/logout", async ([FromForm] string? returnUrl, SignInManager<IdentityUser> signIn, HttpContext http) =>
        {
            await signIn.SignOutAsync();
            // The next visit starts as a brand-new guest; the old guest's progress now belongs to the account.
            http.Response.Cookies.Delete(Owners.GuestCookie);
            return Results.LocalRedirect(Safe(returnUrl));
        });

        group.MapPost("/external", ([FromForm] string provider, [FromForm] string? returnUrl, SignInManager<IdentityUser> signIn) =>
        {
            var redirect = "/account/external-callback?returnUrl=" + Uri.EscapeDataString(Safe(returnUrl));
            var properties = signIn.ConfigureExternalAuthenticationProperties(provider, redirect);
            return Results.Challenge(properties, [provider]);
        });

        group.MapGet("/external-callback", async (string? returnUrl, string? remoteError, SignInManager<IdentityUser> signIn,
            HttpContext http) =>
        {
            if (remoteError is not null) return Back("/account/login", "external", returnUrl, null);
            var info = await signIn.GetExternalLoginInfoAsync();
            if (info is null) return Back("/account/login", "external", returnUrl, null);

            var result = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: true, bypassTwoFactor: true);
            IdentityUser? user;
            if (result.Succeeded)
            {
                user = await signIn.UserManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            }
            else
            {
                // First time with this provider: link it to the account with the same (provider-verified) e-mail,
                // or create one.
                var email = info.Principal.FindFirstValue(ClaimTypes.Email);
                if (string.IsNullOrWhiteSpace(email)) return Back("/account/login", "external-email", returnUrl, null);

                user = await signIn.UserManager.FindByEmailAsync(email);
                if (user is null)
                {
                    user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                    var created = await signIn.UserManager.CreateAsync(user);
                    if (!created.Succeeded) return Back("/account/login", "external", returnUrl, email);
                }
                var linked = await signIn.UserManager.AddLoginAsync(user, info);
                if (!linked.Succeeded) return Back("/account/login", "external", returnUrl, email);
                await signIn.SignInAsync(user, isPersistent: true, info.LoginProvider);
            }

            await http.SignOutAsync(IdentityConstants.ExternalScheme);
            if (user is not null) await AdoptGuestAsync(http, user);
            return Results.LocalRedirect(Safe(returnUrl));
        });
    }

    /// <summary>Whatever the visitor practiced as a guest moves to the account they just entered.</summary>
    private static async Task AdoptGuestAsync(HttpContext http, IdentityUser user)
    {
        if (!http.Request.Cookies.TryGetValue(Owners.GuestCookie, out var guest) || !Guid.TryParse(guest, out _)) return;
        await http.RequestServices.GetRequiredService<IProgressTransfer>()
            .TransferAsync(Owners.Guest(guest), Owners.Account(user.Id), http.RequestAborted);
    }

    private static string Safe(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
            ? returnUrl
            : "/";

    private static IResult Back(string page, string error, string? returnUrl, string? email) =>
        Results.LocalRedirect(QueryString(page, ("error", error), ("returnUrl", Safe(returnUrl)), ("email", email)));

    private static string QueryString(string path, params (string Key, string? Value)[] values) =>
        path + "?" + string.Join("&", values.Where(v => !string.IsNullOrEmpty(v.Value))
            .Select(v => v.Key + "=" + Uri.EscapeDataString(v.Value!)));
}
