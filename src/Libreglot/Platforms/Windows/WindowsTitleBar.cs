using System.Globalization;
using Libreglot.Shared.Services;
using Microsoft.Maui.Platform;

namespace Libreglot.WinUI;

/// <summary>Colors the Windows title bar to match the daisyUI theme.</summary>
public sealed class WindowsTitleBar : IWindowChrome
{
    public void Apply(string background, string foreground, bool dark)
    {
        if (!TryParse(background, out var bg) || !TryParse(foreground, out var fg)) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Microsoft.Maui.Controls.Application.Current is not { } app ||
                app.Windows.FirstOrDefault() is not { } window) return;

            // Makes the min/max/close glyphs light or dark to match.
            app.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;

            // MAUI draws its own title bar over the native one, so color that.
            if (window.TitleBar is not TitleBar titleBar)
                window.TitleBar = titleBar = new TitleBar { Title = window.Title ?? "Libreglot", HeightRequest = 32 };
            titleBar.BackgroundColor = bg;
            titleBar.ForegroundColor = fg;

            if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;

            var buttons = native.AppWindow.TitleBar;
            var nativeBg = bg.ToWindowsColor();
            var nativeFg = fg.ToWindowsColor();
            var inactiveFg = Blend(fg, bg, 0.45f).ToWindowsColor();

            buttons.ButtonBackgroundColor = nativeBg;
            buttons.ButtonForegroundColor = nativeFg;
            buttons.ButtonHoverBackgroundColor = Blend(bg, fg, 0.08f).ToWindowsColor();
            buttons.ButtonHoverForegroundColor = nativeFg;
            buttons.ButtonPressedBackgroundColor = Blend(bg, fg, 0.16f).ToWindowsColor();
            buttons.ButtonPressedForegroundColor = nativeFg;
            buttons.ButtonInactiveBackgroundColor = nativeBg;
            buttons.ButtonInactiveForegroundColor = inactiveFg;
        });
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
}
