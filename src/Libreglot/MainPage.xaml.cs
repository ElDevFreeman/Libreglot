using Microsoft.AspNetCore.Components.WebView;

namespace Libreglot;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();

        // The app's own pages stay in the WebView; any other address (YouTube, sources, legal and social links) opens
        // in the system browser or its app. index.html turns target="_blank" clicks into navigations that come here.
        blazorWebView.UrlLoading += (_, e) =>
        {
            if (IsExternal(e.Url)) e.UrlLoadingStrategy = UrlLoadingStrategy.OpenExternally;
        };

#if WINDOWS
        blazorWebView.BlazorWebViewInitialized += (_, e) =>
        {
            WinUI.WindowsTitleBar.Attach(e.WebView);
            WinUI.YouTubeEmbeds.Attach(e.WebView);
        };
#endif
    }

    // BlazorWebView serves the app from 0.0.0.1 (0.0.0.0 with the legacy origin), the same check as the framework's default.
    private static bool IsExternal(Uri url) => url.Scheme is "http" or "https" && url.Host is not ("0.0.0.1" or "0.0.0.0");
}
