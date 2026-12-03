namespace Libreglot.Application.Accounts;

/// <summary>
/// Signs in with Google in the system browser and brings back the code the API handed to the app
/// (see the API's <c>/account/google</c>). Each app platform listens for the callback its own way.
/// </summary>
public interface IBrowserSignIn
{
    /// <param name="startUri">Where the browser starts, given the address the API has to send it back to.</param>
    /// <returns>The code, or null when the learner closed the browser.</returns>
    Task<string?> GetGoogleCodeAsync(Func<string, Uri> startUri, CancellationToken ct = default);
}
