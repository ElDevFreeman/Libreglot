using Libreglot.Application.Courses;
using Libreglot.Domain.Courses;

namespace Libreglot.Application.Tests.Courses;

public class CourseServiceTests
{
    [Fact]
    public void Course_id_is_target_then_native()
    {
        Assert.Equal("en-es", TestCourses.EnglishForSpanish.Id);
    }

    [Fact]
    public void Course_rejects_same_target_and_native_language()
    {
        var es = new Language("es", "Español", "es-MX");

        Assert.Throws<ArgumentException>(() => new Course(es, es, "Español", "", ""));
    }

    [Fact]
    public async Task Defaults_to_first_course()
    {
        var service = TestCourses.Service(TestCourses.EnglishForSpanish, TestCourses.FrenchForSpanish);

        Assert.Equal("en-es", (await service.GetCurrentAsync()).Id);
    }

    [Fact]
    public async Task Remembers_selected_course()
    {
        var catalog = new FakeCourseCatalog(TestCourses.EnglishForSpanish, TestCourses.FrenchForSpanish);
        var preferences = new FakePreferences();
        var changed = new List<string>();

        var service = new CourseService(catalog, preferences);
        service.Changed += c => changed.Add(c.Id);
        await service.SelectAsync("fr-es");

        Assert.Equal(["fr-es"], changed);
        Assert.Equal("fr-es", (await new CourseService(catalog, preferences).GetCurrentAsync()).Id);
    }

    [Fact]
    public async Task Unknown_saved_course_falls_back_to_first()
    {
        var preferences = new FakePreferences();
        preferences.Values[CourseService.PreferenceKey] = "xx-yy";

        var service = new CourseService(new FakeCourseCatalog(TestCourses.EnglishForSpanish), preferences);

        Assert.Equal("en-es", (await service.GetCurrentAsync()).Id);
    }

    [Fact]
    public async Task Selecting_unknown_course_throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => TestCourses.Service().SelectAsync("xx-yy"));
    }
}
