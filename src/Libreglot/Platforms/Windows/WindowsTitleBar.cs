using System.Globalization;
using Libreglot.Shared.Services;
using Microsoft.Maui.Platform;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WColor = Windows.UI.Color;
using WThickness = Microsoft.UI.Xaml.Thickness;
using WWindow = Microsoft.UI.Xaml.Window;

namespace Libreglot.WinUI;

/// <summary>
/// Title bar drawn by the page, as in VisualFlowControlSystem (TitleBarSky). MAUI leaves the page below its own
/// title bar; here that margin is removed so the page fills the whole window and index.html paints the strip at
/// the top (.app-titlebar, with the logo). That way the theme change wave covers it too. Windows still draws the
/// minimize, maximize and close buttons on top, and the window is dragged from there; <see cref="Apply"/> gives
/// those buttons the theme colors.
/// </summary>
public sealed class WindowsTitleBar : IWindowChrome
{
    private const double DefaultHeight = 32;

    // Resources MAUI uses to keep the page below its title bar (WindowRootView).
    private static readonly string[] ContentMarginKeys = ["NavigationViewContentMargin", "NavigationViewMinimalContentMargin"];

    private static WebView2? _webView;
    private static WindowRootView? _root;
    private static TextBlock? _nativeTitle;
    private static int _titleLookups;
    private static double _height;

    public static void Attach(WebView2 webView)
    {
        _webView = webView;
        _height = ReadHeight();

        var core = webView.CoreWebView2;
        _ = core.AddScriptToExecuteOnDocumentCreatedAsync($"window.libreglotHost = {{ titleBarHeight: {Css(_height)} }};");
        core.NavigationCompleted += (_, _) => _ = PushHeightAsync();

        if (webView.IsLoaded) Hook();
        else webView.Loaded += (_, _) => Hook();
    }

    public void Apply(string background, string foreground, string primary, bool dark)
    {
        if (!TryParse(background, out var bg) || !TryParse(foreground, out var fg)) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Microsoft.Maui.Controls.Application.Current is { } app) app.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
            if (PlatformWindow()?.AppWindow?.TitleBar is not { } buttons) return;

            // Transparent backgrounds: the page's strip (and the wave) shows through.
            var nativeFg = fg.ToWindowsColor();
            buttons.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            buttons.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            buttons.ButtonForegroundColor = nativeFg;
            buttons.ButtonHoverForegroundColor = nativeFg;
            buttons.ButtonPressedForegroundColor = nativeFg;
            buttons.ButtonInactiveForegroundColor = Blend(fg, bg, 0.45f).ToWindowsColor();
            buttons.ButtonHoverBackgroundColor = WithAlpha(fg, 0x1F);
            buttons.ButtonPressedBackgroundColor = WithAlpha(fg, 0x33);
        });
    }

    private static void Hook()
    {
        if (_root is not null || _webView is null) return;

        for (DependencyObject? node = _webView; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is WindowRootView root)
            {
                _root = root;
                break;
            }
        }

        if (_root is null) return;

        // MAUI puts its margins back when its title bar height changes, so they are checked on every pass.
        _root.LayoutUpdated += (_, _) => ExtendContent();
        ExtendContent();

        if (_webView.XamlRoot is { } xamlRoot) xamlRoot.Changed += (_, _) => UpdateHeight();
        if (PlatformWindow()?.AppWindow is { } appWindow)
            appWindow.Changed += (_, args) => { if (args.DidPresenterChange) UpdateHeight(); };
        UpdateHeight();
    }

    private static void ExtendContent()
    {
        if (_root is null) return;

        var changed = false;
        foreach (var key in ContentMarginKeys)
        {
            if (_root.Resources.TryGetValue(key, out var value) && value is WThickness { Left: 0, Top: 0, Right: 0, Bottom: 0 }) continue;
            _root.Resources[key] = new WThickness(0);
            changed = true;
        }

        // The margins are ThemeResources: they are read again when the theme flips (the same trick MAUI uses).
        if (changed)
        {
            var previous = _root.RequestedTheme;
            _root.RequestedTheme = _root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            _root.RequestedTheme = previous;
        }

        // MAUI's own title uses the Windows colors, not the theme's: the page shows the title instead.
        if (_nativeTitle is null && _titleLookups++ < 50) _nativeTitle = FindByName<TextBlock>(_root, "AppTitle");
        if (_nativeTitle is { Opacity: > 0 }) _nativeTitle.Opacity = 0;
    }

    private static void UpdateHeight()
    {
        var height = ReadHeight();
        if (Math.Abs(height - _height) < 0.5) return;
        _height = height;
        _ = PushHeightAsync();
    }

    private static async Task PushHeightAsync()
    {
        try
        {
            if (_webView?.CoreWebView2 is { } core)
                await core.ExecuteScriptAsync($"window.libreglotTitleBar && window.libreglotTitleBar({Css(_height)});");
        }
        catch (Exception)
        {
            // The page is closing or reloading; the height is sent again once it loads.
        }
    }

    // AppWindowTitleBar.Height is in physical pixels; the page works in CSS pixels.
    private static double ReadHeight()
    {
        var window = PlatformWindow();
        if (window?.AppWindow?.Presenter.Kind == AppWindowPresenterKind.FullScreen) return 0;
        var bar = window?.AppWindow?.TitleBar;
        var scale = window?.Content?.XamlRoot?.RasterizationScale ?? _webView?.XamlRoot?.RasterizationScale ?? 1;
        return bar is { Height: > 0 } ? Math.Round(bar.Height / scale) : DefaultHeight;
    }

    private static WWindow? PlatformWindow() =>
        Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as WWindow;

    private static T? FindByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match && match.Name == name) return match;
            if (child is WebView2) continue;
            if (FindByName<T>(child, name) is { } found) return found;
        }
        return null;
    }

    private static bool TryParse(string hex, out Color color)
    {
        color = Colors.Transparent;
        if (hex is not { Length: 7 } || hex[0] != '#' ||
            !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)) return false;

        color = Color.FromArgb(hex);
        return true;
    }

    private static Color Blend(Color a, Color b, float amount) =>
        new(a.Red + (b.Red - a.Red) * amount, a.Green + (b.Green - a.Green) * amount, a.Blue + (b.Blue - a.Blue) * amount);

    private static WColor WithAlpha(Color color, byte alpha)
    {
        var c = color.ToWindowsColor();
        return WColor.FromArgb(alpha, c.R, c.G, c.B);
    }

    private static string Css(double value) => value.ToString(CultureInfo.InvariantCulture);
}
