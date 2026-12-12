using Libreglot.Application.Abstractions;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Lessons;

public sealed class LessonResumeTests
{
    private static readonly Lesson First = new("greetings", "Greetings", "", CefrLevel.A1, LessonCategory.Verbs, 1, 1);
    private static readonly Lesson Second = new("numbers", "Numbers", "", CefrLevel.A1, LessonCategory.Verbs, 2, 2);

    private readonly FakePreferences _preferences = new();

    private LessonService Service(params Lesson[] lessons) =>
        new(new FakeLessons(lessons.Length == 0 ? [First, Second] : lessons), TestCourses.Service(), _preferences);

    [Fact]
    public async Task Without_an_opened_lesson_the_first_one_is_where_to_start()
    {
        var resume = await Service().GetResumeLessonAsync();

        Assert.Equal("greetings", resume?.Slug);
    }

    [Fact]
    public async Task The_last_opened_lesson_is_where_to_continue()
    {
        var service = Service();

        await service.RememberOpenedAsync("numbers");

        Assert.Equal("numbers", (await service.GetResumeLessonAsync())?.Slug);
        Assert.Equal("numbers", _preferences.Values[LessonService.LastLessonKey(TestCourses.EnglishForSpanish.Id)]);
    }

    [Fact]
    public async Task A_remembered_lesson_that_no_longer_exists_falls_back_to_the_first()
    {
        _preferences.Values[LessonService.LastLessonKey(TestCourses.EnglishForSpanish.Id)] = "removed";

        Assert.Equal("greetings", (await Service().GetResumeLessonAsync())?.Slug);
    }

    [Fact]
    public async Task A_course_without_lessons_has_nothing_to_resume()
    {
        Assert.Null(await new LessonService(new FakeLessons([]), TestCourses.Service(), _preferences).GetResumeLessonAsync());
    }

    private sealed class FakeLessons(IReadOnlyList<Lesson> lessons) : ILessonRepository
    {
        public Task<IReadOnlyList<Lesson>> GetAllAsync(string courseId, CancellationToken ct = default) => Task.FromResult(lessons);

        public Task<Lesson?> GetBySlugAsync(string courseId, string slug, CancellationToken ct = default) =>
            Task.FromResult(lessons.FirstOrDefault(l => l.Slug == slug));

        public Task<string?> GetContentHtmlAsync(string courseId, string slug, CancellationToken ct = default) => Task.FromResult<string?>(null);

        public Task<LessonDocument?> GetDocumentAsync(string courseId, string slug, CancellationToken ct = default) =>
            Task.FromResult<LessonDocument?>(null);
    }
}
