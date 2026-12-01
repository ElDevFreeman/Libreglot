namespace Libreglot.Shared.Services;

/// <summary>
/// Native window chrome (e.g. the Windows title bar) that should follow the app theme.
/// Only the MAUI app registers one; on the web it's absent.
/// </summary>
public interface IWindowChrome
{
    /// <param name="background">Theme base color, <c>#rrggbb</c>.</param>
    /// <param name="foreground">Theme text color, <c>#rrggbb</c>.</param>
    /// <param name="primary">Theme primary color (logo accent), <c>#rrggbb</c>.</param>
    void Apply(string background, string foreground, string primary, bool dark);
}
