using Libreglot.Application.Abstractions;
using Libreglot.Domain.Courses;

namespace Libreglot.Application.Courses;

/// <summary>Knows which course the learner is studying and remembers the choice on the device.</summary>
public sealed class CourseService(ICourseCatalog catalog, IPreferenceStore preferences)
{
    public const string PreferenceKey = "course";

    private Course? _current;

    /// <summary>Raised after the learner switches to another course.</summary>
    public event Action<Course>? Changed;

    public Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default) => catalog.GetAllAsync(ct);

    public async Task<Course> GetCurrentAsync(CancellationToken ct = default)
    {
        if (_current is not null) return _current;

        var courses = await catalog.GetAllAsync(ct);
        if (courses.Count == 0)
            throw new InvalidOperationException("No courses are installed.");

        var saved = await preferences.GetAsync(PreferenceKey, ct);
        return _current = courses.FirstOrDefault(c => c.Id == saved) ?? courses[0];
    }

    public async Task SelectAsync(string courseId, CancellationToken ct = default)
    {
        var course = (await catalog.GetAllAsync(ct)).FirstOrDefault(c => c.Id == courseId)
                     ?? throw new ArgumentException($"Unknown course '{courseId}'.", nameof(courseId));

        await preferences.SetAsync(PreferenceKey, course.Id, ct);
        if (_current?.Id == course.Id) return;

        _current = course;
        Changed?.Invoke(course);
    }

    /// <summary>Picks up a course chosen elsewhere (another device) after a sync.</summary>
    public async Task RefreshAsync(CancellationToken ct = default)
    {
        var saved = await preferences.GetAsync(PreferenceKey, ct);
        if (saved is null || saved == _current?.Id) return;
        var course = (await catalog.GetAllAsync(ct)).FirstOrDefault(c => c.Id == saved);
        if (course is null) return;
        _current = course;
        Changed?.Invoke(course);
    }
}
