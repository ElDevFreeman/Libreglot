namespace Libreglot.Content;

/// <summary>
/// Where the raw course files come from: embedded in the app, or downloaded on demand by the web.
/// Paths are relative to a course folder, e.g. <c>vocabulary.json</c> or <c>lessons/verb-to-be.md</c>.
/// </summary>
public interface IContentSource
{
    /// <summary>Folder names of the installed courses (e.g. <c>en-es</c>).</summary>
    Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default);

    /// <summary>Returns <c>null</c> when the file doesn't exist.</summary>
    Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default);
}
