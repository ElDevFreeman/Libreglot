namespace Libreglot.Shared.Components;

/// <summary>
/// Tells the quick lookup in the top bar and the dictionary page that a favorite word changed in the other one,
/// so both show the same stars without reloading. One instance is cascaded by MainLayout.
/// </summary>
public sealed class QuickLookupFavorites
{
    /// <summary>Raised with the sender and the course whose favorites changed.</summary>
    public event Action<object, string>? Changed;

    public void Notify(object sender, string courseId) => Changed?.Invoke(sender, courseId);
}
