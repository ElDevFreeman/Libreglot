using System.Text.Json.Serialization;

namespace Libreglot.Application.Api;

// Wire format of the API's account endpoints, shared by the server and the apps. Login, register and refresh are
// ASP.NET Core Identity's (MapIdentityApi); the rest are Libreglot's.

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record TokenResponse(string AccessToken, long ExpiresIn, string RefreshToken);

public sealed record ProvidersResponse(bool Google);

/// <param name="Id">The account's id; the progress it owns on the server is <c>u:{Id}</c>.</param>
public sealed record MeResponse(string Id, string Email);

/// <summary>Trades the code that <c>/account/google/callback</c> handed to the app for tokens.</summary>
public sealed record GoogleCodeRequest(string Code);

/// <summary>Problem details as Identity and the API return them (only the parts the apps read).</summary>
public sealed record ApiProblem(string? Title, string? Detail, Dictionary<string, string[]>? Errors)
{
    [JsonIgnore]
    public string? FirstErrorCode => Errors?.Keys.FirstOrDefault();
}
