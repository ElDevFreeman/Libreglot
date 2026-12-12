using System.Text.Json;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;
using Libreglot.Content;
using Libreglot.Infrastructure.Content;

namespace Libreglot.Application.Tests.Content;

/// <summary>Every voice heard in a course (dictation, sentences, lesson dialogue) has a generator voice of its gender.</summary>
public class CourseVoicesTests
{
    private static readonly ContentStore Store = new(new EmbeddedContentSource());

    public static TheoryData<string> CourseIds => new(Store.GetCourseIdsAsync().Result);

    // Gender of the generator voices: Kokoro v0.19 speaker ids and the Piper models (with their speaker id).
    private static readonly Dictionary<string, VoiceGender> KokoroGenders = new()
    {
        ["0"] = VoiceGender.Female, ["1"] = VoiceGender.Female, ["2"] = VoiceGender.Female, ["3"] = VoiceGender.Female,
        ["4"] = VoiceGender.Female, ["7"] = VoiceGender.Female, ["8"] = VoiceGender.Female,
        ["5"] = VoiceGender.Male, ["6"] = VoiceGender.Male, ["9"] = VoiceGender.Male, ["10"] = VoiceGender.Male
    };

    private static readonly Dictionary<string, VoiceGender> PiperGenders = new()
    {
        ["vits-piper-fr_FR-siwis-medium/0"] = VoiceGender.Female,
        ["vits-piper-fr_FR-upmc-medium/0"] = VoiceGender.Female,
        ["vits-piper-fr_FR-upmc-medium/1"] = VoiceGender.Male,
        ["vits-piper-fr_FR-tom-medium/0"] = VoiceGender.Male,
        ["vits-piper-fr_FR-tjiho-model1/0"] = VoiceGender.Male
    };

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_speaker_has_a_gender_and_a_voice_of_that_gender(string courseId)
    {
        var cast = await new ContentCourseCastRepository(Store).GetAsync(courseId);
        var voices = Voices(courseId);
        var speakers = (await SpeakersAsync(courseId, cast)).Order().ToList();

        var problems = speakers
            .Select(s => (Speaker: s, Gender: cast.GenderOf(s), Voice: voices.GetValueOrDefault(s)))
            .Where(s => s.Gender == VoiceGender.Unknown || s.Voice != s.Gender)
            .Select(s => $"{s.Speaker} (course: {s.Gender}, voice: {s.Voice})")
            .ToList();

        Assert.True(problems.Count == 0, "Add them to course.json \"genders\" and voices.*.json: " + string.Join(", ", problems));
        Assert.Contains(CourseAudio.Narrator, speakers);
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Named_characters_have_a_gender(string courseId)
    {
        var cast = await new ContentCourseCastRepository(Store).GetAsync(courseId);

        Assert.All(cast.Characters, c => Assert.NotEqual(VoiceGender.Unknown, cast.GenderOf(c)));
    }

    [Fact]
    public async Task Lesson_labels_resolve_to_the_course_characters()
    {
        var en = await new ContentCourseCastRepository(Store).GetAsync("en-es");
        var fr = await new ContentCourseCastRepository(Store).GetAsync("fr-es");

        Assert.Equal("whitfield", en.SpeakerId("Mr. Whitfield"));
        Assert.Equal(VoiceGender.Female, en.GenderOf(en.SpeakerId("Valentina")));
        Assert.Equal(VoiceGender.Male, en.GenderOf(en.SpeakerId("Diego")));
        Assert.Equal("odile", fr.SpeakerId("Madame Bernard"));
        Assert.Equal(VoiceGender.Female, fr.GenderOf(fr.SpeakerId("Narrador (vendedora)")));
        Assert.Equal(VoiceGender.Male, fr.GenderOf(fr.SpeakerId("Hugo (message)")));
    }

    private static async Task<HashSet<string>> SpeakersAsync(string courseId, CourseCast cast)
    {
        var speakers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in await new ContentDictationRepository(Store).GetByLevelAsync(courseId, null))
            speakers.Add(CourseAudio.ForDictation(p, fromSentences: false, cast).Speaker);
        foreach (var s in await new ContentSentenceRepository(Store).GetByLevelAsync(courseId, null))
            speakers.Add(CourseAudio.SentenceSpeaker(s.Sentence, cast.Characters));

        var lessons = new ContentLessonRepository(Store);
        foreach (var lesson in await lessons.GetAllAsync(courseId))
        {
            var document = (await lessons.GetDocumentAsync(courseId, lesson.Slug))!;
            foreach (var line in document.Sections.SelectMany(s => s.Dialogue))
                if (CourseAudio.ForDialogue(line, cast) is { } audio) speakers.Add(audio.Speaker);
        }
        return speakers;
    }

    private static Dictionary<string, VoiceGender> Voices(string courseId)
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Libreglot.slnx"))) dir = Path.GetDirectoryName(dir)!;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "tools", "generate-audio", $"voices.{courseId.Split('-')[0]}.json")));

        var voices = new Dictionary<string, VoiceGender>();
        foreach (var voice in json.RootElement.EnumerateObject())
        {
            var value = voice.Value;
            voices[voice.Name] = value.ValueKind switch
            {
                JsonValueKind.Number => KokoroGenders.GetValueOrDefault(value.GetRawText()),
                JsonValueKind.Object when value.TryGetProperty("model", out var model) =>
                    PiperGenders.GetValueOrDefault($"{model.GetString()}/{(value.TryGetProperty("sid", out var sid) ? sid.GetInt32() : 0)}"),
                JsonValueKind.Object => KokoroGenders.GetValueOrDefault(value.GetProperty("sid").GetRawText()),
                _ => VoiceGender.Unknown
            };
        }
        return voices;
    }
}
