namespace Libreglot.Shared.Components;

internal static class Streaks
{
    private static readonly System.Globalization.CultureInfo Spanish = new("es-MX");

    public static string Days(int n) => n == 1 ? "1 día" : $"{n} días";

    /// <summary>Single-letter weekday, e.g. "L" for lunes.</summary>
    public static string Weekday(DateOnly day) => day.ToString("ddd", Spanish)[..1].ToUpperInvariant();
}
