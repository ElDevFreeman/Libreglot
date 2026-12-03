using Libreglot.Application.Accounts;
using Microsoft.AspNetCore.Components;

namespace Libreglot.Web.Client;

/// <summary>
/// Google sign-in on the web: the whole page goes to Google and comes back to the account page with the code in the
/// fragment (<c>#code=…</c>), which the page exchanges (see AccountPage).
/// </summary>
internal sealed class RedirectSignIn(NavigationManager navigation) : IBrowserSignIn
{
    public Task<string?> GetGoogleCodeAsync(Func<string, Uri> startUri, CancellationToken ct = default)
    {
        var back = navigation.Uri.Split('#')[0];
        navigation.NavigateTo(startUri(back).AbsoluteUri, forceLoad: true);
        // The page unloads; the sign-in finishes when it comes back.
        return new TaskCompletionSource<string?>().Task;
    }
}
