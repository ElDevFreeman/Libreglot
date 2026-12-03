using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Libreglot.Content;

/// <summary>Parses the course files of an <see cref="IContentSource"/> once and keeps them in memory.</summary>
internal sealed class ContentStore(IContentSource source)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly ConcurrentDictionary<string, Task<object?>> _cache = new();

    public Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default) => source.GetCourseIdsAsync(ct);

    public Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default) =>
        source.ReadTextAsync(courseId, file, ct);

    /// <summary>Deserializes a JSON file once and caches it. Missing files return <c>default</c>.</summary>
    public async Task<T?> ReadAsync<T>(string courseId, string file, CancellationToken ct = default)
    {
        var key = $"{courseId}/{file}";
        var task = _cache.GetOrAdd(key, _ => ParseAsync<T>(courseId, file));
        try
        {
            return (T?)await task.WaitAsync(ct);
        }
        catch when (task.IsFaulted && task.Exception!.InnerException is not InvalidDataException)
        {
            // A failed download shouldn't stick: the next caller tries again. Broken files fail every time anyway.
            _cache.TryRemove(new KeyValuePair<string, Task<object?>>(key, task));
            throw;
        }
    }

    public async Task<IReadOnlyList<T>> ReadListAsync<T>(string courseId, string file, CancellationToken ct = default) =>
        await ReadAsync<List<T>>(courseId, file, ct) ?? [];

    private async Task<object?> ParseAsync<T>(string courseId, string file)
    {
        var text = await source.ReadTextAsync(courseId, file);
        try
        {
            return text is null ? default(T) : JsonSerializer.Deserialize<T>(text, Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid content file 'content/{courseId}/{file}': {ex.Message}", ex);
        }
    }
}
