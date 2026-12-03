using System.Reflection;
using Libreglot.Content;

namespace Libreglot.Infrastructure.Content;

/// <summary>
/// Reads the files under <c>Libreglot.Content/Courses/</c>, embedded in this assembly as <c>content/{courseId}/{file}</c>.
/// Each course is a folder (e.g. <c>en-es</c>) with a <c>course.json</c> plus one JSON file per activity.
/// </summary>
public sealed class EmbeddedContentSource : IContentSource
{
    private const string Prefix = "content/";

    private readonly Assembly _assembly = typeof(EmbeddedContentSource).Assembly;
    private readonly Dictionary<string, string> _resources;
    private readonly IReadOnlyList<string> _courseIds;

    public EmbeddedContentSource()
    {
        _resources = _assembly.GetManifestResourceNames()
            .Where(n => n.Replace('\\', '/').StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(n => n.Replace('\\', '/')[Prefix.Length..].ToLowerInvariant(), n => n);
        _courseIds = _resources.Keys
            .Where(k => k.EndsWith("/course.json", StringComparison.Ordinal))
            .Select(k => k[..k.IndexOf('/')])
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    public Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default) => Task.FromResult(_courseIds);

    public Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default)
    {
        if (!_resources.TryGetValue($"{courseId}/{file}".ToLowerInvariant(), out var name)) return Task.FromResult<string?>(null);

        using var stream = _assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return Task.FromResult<string?>(reader.ReadToEnd());
    }
}
