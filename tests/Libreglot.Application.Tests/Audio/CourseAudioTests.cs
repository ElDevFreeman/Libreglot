using Libreglot.Application.Audio;
using Libreglot.Application.Dictation;

namespace Libreglot.Application.Tests.Audio;

public class CourseAudioTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Narrator")]
    public void Lines_without_speaker_use_the_narrator_file(string? speaker)
    {
        Assert.Equal(DictationAudio.FileName("Hi.", "narrator"), CourseAudio.FileName("Hi.", speaker));
        Assert.Equal(CourseAudio.FileName("Hi.", "narrator"), DictationAudio.FileName("Hi.", speaker ?? ""));
    }

    [Fact]
    public void File_name_is_the_shared_hash_of_speaker_and_text()
    {
        // SHA-256 of "ben|Hello there.", first 8 bytes: the generator and the app must agree on it.
        Assert.Equal("164a77565f4e5c18.mp3", CourseAudio.FileName(" Hello there. ", "BEN"));
    }

    [Fact]
    public void Url_points_to_the_course_audio_folder()
    {
        Assert.Equal("_content/Libreglot.Shared/audio/en-es/164a77565f4e5c18.mp3", CourseAudio.Url("en-es", "164a77565f4e5c18.mp3"));
    }

    [Theory]
    [InlineData("(marca el número) Hello, may I speak to Mr. Ortiz?", "Hello, may I speak to Mr. Ortiz?")]
    [InlineData("Oh! Sorry about that. (cuelga y vuelve a marcar)", "Oh! Sorry about that.")]
    [InlineData("Sure. (música) …", "Sure. …")]
    [InlineData("I'm fine (bajito), thanks.", "I'm fine, thanks.")]
    [InlineData("No stage directions here.", "No stage directions here.")]
    [InlineData("(achoo!)", "(achoo!)")]
    public void Spoken_text_leaves_out_stage_directions(string text, string spoken)
    {
        Assert.Equal(spoken, CourseAudio.SpokenText(text));
    }

    [Fact]
    public void Sentences_rotate_over_the_characters_and_the_narrator()
    {
        string[] characters = ["Sofia", "ben", "maya", "omar"];
        var texts = Enumerable.Range(1, 60).Select(i => $"Sentence number {i}.").ToList();

        var speakers = texts.Select(t => CourseAudio.SentenceSpeaker(t, characters)).ToList();

        Assert.All(speakers, s => Assert.Contains(s, new[] { "sofia", "ben", "maya", "omar", "narrator" }));
        Assert.True(speakers.Distinct().Count() >= 4, string.Join(", ", speakers.Distinct()));
        // Stable: the same text always gets the same voice, whatever the order of the characters.
        Assert.Equal(speakers, texts.Select(t => CourseAudio.SentenceSpeaker(" " + t + " ", characters.Reverse())));
        Assert.Equal("narrator", CourseAudio.SentenceSpeaker("Hi.", []));
    }
}
