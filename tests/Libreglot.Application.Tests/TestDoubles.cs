using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Courses;

namespace Libreglot.Application.Tests;

internal sealed class FakeCourseCatalog(params Course[] courses) : ICourseCatalog
{
    public Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Course>>(courses);
}

internal sealed class FakePreferences : IPreferenceStore
{
    public Dictionary<string, string> Values { get; } = [];

    public Task<string?> GetAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(Values.GetValueOrDefault(key));

    public Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }
}

internal static class TestCourses
{
    public static readonly Course EnglishForSpanish = new(
        new Language("en", "Inglés", "en-US"), new Language("es", "Español", "es-MX"), "Inglés", "", "Hi!");

    public static readonly Course FrenchForSpanish = new(
        new Language("fr", "Francés", "fr-FR"), new Language("es", "Español", "es-MX"), "Francés", "", "Salut !");

    public static CourseService Service(params Course[] courses) =>
        new(new FakeCourseCatalog(courses.Length == 0 ? [EnglishForSpanish] : courses), new FakePreferences());
}
