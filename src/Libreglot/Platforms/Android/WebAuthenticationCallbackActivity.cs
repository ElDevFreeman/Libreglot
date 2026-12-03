using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Libreglot;

/// <summary>Receives the <c>libreglot://auth</c> callback of the Google sign-in (see Accounts/BrowserSignIn).</summary>
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataScheme = "libreglot", DataHost = "auth")]
public class WebAuthenticationCallbackActivity : Microsoft.Maui.Authentication.WebAuthenticatorCallbackActivity
{
}
