using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Libreglot.WinUI;

/// <summary>
/// The app's pages come from https://0.0.0.1, which YouTube doesn't accept as the site embedding a video: the
/// player shows "This video is unavailable" (errors 152/153). YouTube asks apps to identify themselves in the
/// Referer header with their id (https://org.libreglot.app), so that header is set on YouTube's requests.
/// </summary>
public static class YouTubeEmbeds
{
    private const string AppReferrer = "https://org.libreglot.app/";

    private static readonly string[] Hosts = ["https://www.youtube.com/*", "https://www.youtube-nocookie.com/*"];

    public static void Attach(WebView2 webView)
    {
        var core = webView.CoreWebView2;
        foreach (var host in Hosts)
            core.AddWebResourceRequestedFilter(host, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);

        core.WebResourceRequested += (_, e) =>
        {
            var headers = e.Request.Headers;
            if (!headers.Contains("Referer") || headers.GetHeader("Referer").StartsWith("https://0.0.0.1", StringComparison.Ordinal))
                headers.SetHeader("Referer", AppReferrer);
        };
    }
}
