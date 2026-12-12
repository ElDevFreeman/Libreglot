using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;
using Libreglot.Application.Lessons;

namespace Libreglot.Application.Tests.Audio;

public class CourseCastTests
{
    private static readonly CourseCast Cast = new(
        new Dictionary<string, string> { ["sofia"] = "Sofía", ["Whitfield"] = "Mr. Whitfield", ["carmen"] = "Carmen", ["odile"] = "Madame Bernard" },
        new Dictionary<string, VoiceGender> { ["sofia"] = VoiceGender.Female, ["WHITFIELD"] = VoiceGender.Male, ["vendedora"] = VoiceGender.Female });

    [Theory]
    [InlineData("Sofía", "sofia")]
    [InlineData("sofía", "sofia")]
    [InlineData("Mr. Whitfield", "whitfield")]
    [InlineData("Madame Bernard", "odile")]
    [InlineData("Odile", "odile")]
    [InlineData("Carmen (on screen)", "carmen")]
    [InlineData("Hugo (message)", "hugo")]
    [InlineData("Monsieur Petit (narrador)", "monsieur-petit")]
    [InlineData("Narrador (vendedora)", "vendedora")]
    [InlineData("Narrador (contrôleur)", "controleur")]
    [InlineData("Narrator (Mr. Ortiz)", "mr-ortiz")]
    [InlineData("Narrador", "narrator")]
    [InlineData("Narrator", "narrator")]
    [InlineData("Call handler", "call-handler")]
    [InlineData("Secrétaire", "secretaire")]
    [InlineData("  ", "narrator")]
    [InlineData("All", "narrator")]
    [InlineData("Todos", "narrator")]
    public void Dialogue_labels_resolve_to_a_speaker_id(string label, string id)
    {
        Assert.Equal(id, Cast.SpeakerId(label));
    }

    [Fact]
    public void Gender_comes_from_the_course_and_is_unknown_otherwise()
    {
        Assert.Equal(VoiceGender.Female, Cast.GenderOf("sofia"));
        Assert.Equal(VoiceGender.Male, Cast.GenderOf("Whitfield"));
        Assert.Equal(VoiceGender.Female, Cast.GenderOf(Cast.SpeakerId("Narrador (vendedora)")));
        Assert.Equal(VoiceGender.Unknown, Cast.GenderOf("ghost"));
        Assert.Equal(VoiceGender.Unknown, Cast.GenderOf(null));
    }

    [Fact]
    public void Dialogue_line_audio_uses_the_speaker_voice_and_the_spoken_text()
    {
        var line = new DialogueLine("Mr. Whitfield", "<em>(sonríe)</em> Good morning.", "(sonríe) Good morning.");

        var audio = Assert.IsType<LineAudio>(CourseAudio.ForDialogue(line, Cast));

        Assert.Equal("whitfield", audio.Speaker);
        Assert.Equal("Good morning.", audio.Text);
        Assert.Equal(CourseAudio.FileName("Good morning.", "whitfield"), audio.FileName);
        Assert.Equal(VoiceGender.Male, audio.Gender);
    }

    [Fact]
    public void Characters_are_the_named_speakers()
    {
        Assert.Equal(["carmen", "odile", "sofia", "whitfield"], Cast.Characters.Order());
        Assert.Empty(CourseCast.Empty.Characters);
    }
}
