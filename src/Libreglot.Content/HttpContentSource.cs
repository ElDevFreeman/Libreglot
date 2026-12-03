using System.Collections.Concurrent;
using System.Net;

namespace Libreglot.Content;

/// <summary>
/// Course files served next to the web app (<c>content/{courseId}/{file}</c>). The app opens as soon as the files its
/// first page needs arrive; <see cref="PrefetchAsync"/> brings the rest in the background, and a file a page asks for
/// is fetched right away instead of waiting its turn.
/// </summary>
public sealed class HttpContentSource : IContentSource
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, string> _files;
    private readonly IReadOnlyList<string> _courseIds;
    private readonly ConcurrentDictionary<string, Task<string?>> _downloads = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="http">Client whose base address is the web app's.</param>
    /// <param name="files">Every course file, relative to <c>content/</c> (e.g. <c>en-es/lessons.json</c>).</param>
    public HttpContentSource(HttpClient http, IEnumerable<string> files)
    {
        _http = http;
        _files = files.Select(f => f.Replace('\\', '/').Trim('/')).Where(f => f.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(f => f, StringComparer.OrdinalIgnoreCase);
        _courseIds = _files.Values.Where(f => f.EndsWith("/course.json", StringComparison.OrdinalIgnoreCase) && f.Count(c => c == '/') == 1)
            .Select(f => f[..f.IndexOf('/')])
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    public Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default) => Task.FromResult(_courseIds);

    public Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default) =>
        _files.TryGetValue($"{courseId}/{file}", out var path) ? Download(path).WaitAsync(ct) : Task.FromResult<string?>(null);

    /// <summary>
    /// Downloads every file not asked for yet, a few at a time: first what each course opens with, then the
    /// activities, then the lessons. Failures are left for when a page asks for the file.
    /// </summary>
    public async Task PrefetchAsync(int parallel = 3, CancellationToken ct = default)
    {
        var queue = new ConcurrentQueue<string>(_files.Values
            .OrderBy(f => f.EndsWith("/course.json", StringComparison.OrdinalIgnoreCase) ? 0 : f.Contains("/lessons/") ? 2 : 1)
            .ThenBy(f => f, StringComparer.Ordinal));

        async Task Worker()
        {
            while (!ct.IsCancellationRequested && queue.TryDequeue(out var path))
            {
                try { await Download(path); }
                catch (Exception) when (!ct.IsCancellationRequested) { }
            }
        }

        await Task.WhenAll(Enumerable.Range(0, Math.Max(1, parallel)).Select(_ => Worker()));
    }

    private Task<string?> Download(string path)
    {
        var task = _downloads.GetOrAdd(path, FetchAsync);
        if (!task.IsFaulted && !task.IsCanceled) return task;

        // A failed download (e.g. offline for a moment) shouldn't stick: try again.
        _downloads.TryRemove(new KeyValuePair<string, Task<string?>>(path, task));
        return _downloads.GetOrAdd(path, FetchAsync);
    }

    private async Task<string?> FetchAsync(string path)
    {
        using var response = await _http.GetAsync("content/" + path);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
