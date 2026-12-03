using Libreglot.Application.Dictation;
using Libreglot.Content;
using Libreglot.Infrastructure.Content;

namespace Libreglot.Application.Tests.Content;

/// <summary>Guards the community-editable files in Libreglot.Content/Courses against typos.</summary>
public class ContentFilesTests
{
    private static readonly ContentStore Store = new(new EmbeddedContentSource());

    public static TheoryData<string> CourseIds => new(Store.GetCourseIdsAsync().Result);

    [Fact]
    public async Task English_for_spanish_course_is_installed()
    {
        var courses = await new ContentCourseCatalog(Store).GetAllAsync();

        var course = Assert.Single(courses, c => c.Id == "en-es");
        Assert.Equal("en-US", course.Target.SpeechLocale);
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_course_file_parses_and_has_content(string courseId)
    {
        Assert.NotEmpty(await new ContentDictationRepository(Store).GetByLevelAsync(courseId, null));
        Assert.NotEmpty(await new ContentSentenceRepository(Store).GetByLevelAsync(courseId, null));
        Assert.NotEmpty(await new ContentVocabularyRepository(Store).GetAllAsync(courseId));
        Assert.NotNull(await new ContentIrregularVerbRepository(Store).GetAllAsync(courseId));
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_listed_lesson_has_a_markdown_file(string courseId)
    {
        var repository = new ContentLessonRepository(Store);
        var lessons = await repository.GetAllAsync(courseId);

        Assert.All(lessons, l => Assert.False(string.IsNullOrWhiteSpace(repository.GetContentHtmlAsync(courseId, l.Slug).Result), l.Slug));
        Assert.Equal(lessons.Count, lessons.Select(l => l.Slug).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_dictation_speaker_has_a_voice(string courseId)
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Libreglot.slnx"))) dir = Path.GetDirectoryName(dir)!;
        var voices = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Path.Combine(dir, "tools", "generate-audio", $"voices.{courseId.Split('-')[0]}.json"))).RootElement;

        var phrases = await new ContentDictationRepository(Store).GetByLevelAsync(courseId, null);

        Assert.All(phrases, p => Assert.True(voices.TryGetProperty(DictationAudio.SpeakerOf(p), out _), $"{p.Speaker}: {p.Text}"));
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_dictation_character_has_a_display_name(string courseId)
    {
        var course = (await new ContentCourseCatalog(Store).GetAllAsync()).Single(c => c.Id == courseId);
        var phrases = await new ContentDictationRepository(Store).GetByLevelAsync(courseId, null);

        Assert.All(phrases.Where(p => DictationAudio.SpeakerOf(p) != DictationAudio.DefaultSpeaker),
            p => Assert.NotNull(course.SpeakerName(p.Speaker)));
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_word_picture_is_bundled(string courseId)
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Libreglot.slnx"))) dir = Path.GetDirectoryName(dir)!;
        var pictures = Path.Combine(dir, "src", "Libreglot.Shared", "wwwroot", "img", "words");

        var words = await new ContentVocabularyRepository(Store).GetAllAsync(courseId);

        Assert.All(words.Where(w => w.HasPicture), w => Assert.True(File.Exists(Path.Combine(pictures, w.Image + ".svg")), $"{w.Term}: {w.Image}"));
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Enough_words_can_be_named_from_their_picture(string courseId)
    {
        var words = await new ContentVocabularyRepository(Store).GetAllAsync(courseId);
        // "New words" starts by guessing from the picture, so it needs words whose picture shows them.
        Assert.True(words.Count(w => w.IsExactPicture) >= 100);
        Assert.Contains(words, w => w.HasPicture && !w.IsExactPicture);
    }

    [Fact]
    public async Task Unknown_course_has_no_content()
    {
        Assert.Empty(await new ContentVocabularyRepository(Store).GetAllAsync("xx-yy"));
    }
}
