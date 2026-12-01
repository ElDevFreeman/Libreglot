using System.Globalization;
using Libreglot.Shared.Services;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform;

namespace Libreglot.WinUI;

/// <summary>
/// Colors the Windows title bar to match the daisyUI theme and shows the Libreglot logo in it
/// (same mark as Shared/Components/Logo.razor).
/// </summary>
public sealed class WindowsTitleBar : IWindowChrome
{
    // Heroicons "language" (MIT, Tailwind Labs).
    private const string LanguageIconPath =
        "m10.5 21 5.25-11.25L21 21m-9-3h7.5M3 5.621a48.474 48.474 0 0 1 6-.371m0 0c1.12 0 2.233.038 3.334.114M9 5.25V3m3.334 2.364C11.176 10.658 7.69 15.08 3 17.502m9.334-12.138c.896.061 1.785.147 2.666.257m-4.589 8.495a18.023 18.023 0 0 1-3.827-5.802";

    private Microsoft.Maui.Controls.Shapes.Path? _icon;
    private Span? _libre;
    private Span? _glot;

    public void Apply(string background, string foreground, string primary, bool dark)
    {
        if (!TryParse(background, out var bg) || !TryParse(foreground, out var fg) || !TryParse(primary, out var accent)) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Microsoft.Maui.Controls.Application.Current is not { } app ||
                app.Windows.FirstOrDefault() is not { } window) return;

            // Makes the min/max/close glyphs light or dark to match.
            app.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;

            // MAUI draws its own title bar over the native one, so color that.
            if (window.TitleBar is not TitleBar titleBar)
                window.TitleBar = titleBar = new TitleBar { HeightRequest = 32, LeadingContent = CreateLogo() };
            titleBar.BackgroundColor = bg;
            titleBar.ForegroundColor = fg;
            if (_icon is not null) _icon.Stroke = accent;
            if (_libre is not null) _libre.TextColor = fg;
            if (_glot is not null) _glot.TextColor = accent;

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

    private View CreateLogo()
    {
        _icon = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(LanguageIconPath)!,
            StrokeThickness = 1.5,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 24,
            HeightRequest = 24,
            Scale = 0.75,
            VerticalOptions = LayoutOptions.Center
        };
        _libre = new Span { Text = "Libre" };
        _glot = new Span { Text = "glot" };

        return new HorizontalStackLayout
        {
            Spacing = 2,
            Padding = new Thickness(8, 0, 0, 0),
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                _icon,
                new Label
                {
                    FontFamily = "SpaceGroteskBold",
                    FontSize = 15,
                    VerticalOptions = LayoutOptions.Center,
                    FormattedText = new FormattedString { Spans = { _libre, _glot } }
                }
            }
        };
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
