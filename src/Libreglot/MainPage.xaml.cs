namespace Libreglot;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();

#if WINDOWS
        blazorWebView.BlazorWebViewInitialized += (_, e) =>
        {
            WinUI.WindowsTitleBar.Attach(e.WebView);
            WinUI.YouTubeEmbeds.Attach(e.WebView);
        };
#endif
    }
}
