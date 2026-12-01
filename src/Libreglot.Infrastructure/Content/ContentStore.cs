using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Libreglot.Infrastructure.Content;

/// <summary>
/// Reads the files under <c>Content/</c>, embedded in this assembly as <c>content/{courseId}/{file}</c>.
/// Each course is a folder (e.g. <c>en-es</c>) with a <c>course.json</c> plus one JSON file per activity.
/// </summary>
internal sealed class ContentStore
{
    private const string Prefix = "content/";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Assembly _assembly = typeof(ContentStore).Assembly;
    private readonly ConcurrentDictionary<string, object?> _cache = new();
    private readonly Dictionary<string, string> _resources;

    public ContentStore()
    {
        _resources = _assembly.GetManifestResourceNames()
            .Where(n => n.Replace('\\', '/').StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(n => n.Replace('\\', '/')[Prefix.Length..].ToLowerInvariant(), n => n);
    }

    /// <summary>Folder names that contain a <c>course.json</c>.</summary>
    public IEnumerable<string> CourseIds =>
        _resources.Keys
            .Where(k => k.EndsWith("/course.json", StringComparison.Ordinal))
            .Select(k => k[..k.IndexOf('/')])
            .Order(StringComparer.Ordinal);

    public string? ReadText(string courseId, string file)
    {
        if (!_resources.TryGetValue($"{courseId}/{file}".ToLowerInvariant(), out var name)) return null;

        using var stream = _assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Deserializes a JSON file once and caches it. Missing files return <c>default</c>.</summary>
    public T? Read<T>(string courseId, string file) =>
        (T?)_cache.GetOrAdd($"{courseId}/{file}", _ =>
        {
            var text = ReadText(courseId, file);
            try
            {
                return text is null ? default : JsonSerializer.Deserialize<T>(text, Json);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"Invalid content file 'content/{courseId}/{file}': {ex.Message}", ex);
            }
        });

    public IReadOnlyList<T> ReadList<T>(string courseId, string file) => Read<List<T>>(courseId, file) ?? [];
}
