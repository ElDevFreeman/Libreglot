using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Audio;

public class DictationVoiceTests
{
    private static readonly CourseCast Cast = new(
        new Dictionary<string, string> { ["sofia"] = "Sofía", ["ben"] = "Ben" },
        new Dictionary<string, VoiceGender> { ["sofia"] = VoiceGender.Female, ["ben"] = VoiceGender.Male, ["narrator"] = VoiceGender.Female });

    [Fact]
    public void Dictation_phrases_keep_their_character_voice()
    {
        var phrase = new DictationPhrase("I'm going home.", "", "", CefrLevel.A1, "ben");

        var audio = CourseAudio.ForDictation(phrase, fromSentences: false, Cast);

        Assert.Equal(new LineAudio("ben", "I'm going home.", CourseAudio.FileName("I'm going home.", "ben"), VoiceGender.Male), audio);
    }

    [Fact]
    public void Phrases_without_speaker_use_the_narrator()
    {
        var phrase = new DictationPhrase("I'm going home.", "", "", CefrLevel.A1);

        var audio = CourseAudio.ForDictation(phrase, fromSentences: false, Cast);

        Assert.Equal("narrator", audio.Speaker);
        Assert.Equal(VoiceGender.Female, audio.Gender);
    }

    [Fact]
    public void Course_sentences_get_a_rotating_character_voice()
    {
        var phrase = new DictationPhrase("I am from Mexico.", "", "", CefrLevel.A1);

        var audio = CourseAudio.ForDictation(phrase, fromSentences: true, Cast);

        Assert.Equal(CourseAudio.SentenceSpeaker("I am from Mexico.", Cast.Characters), audio.Speaker);
        Assert.Equal(CourseAudio.FileName("I am from Mexico.", audio.Speaker), audio.FileName);
        Assert.Equal(Cast.GenderOf(audio.Speaker), audio.Gender);
    }

    [Fact]
    public void Dialogue_lines_with_nothing_to_say_have_no_audio()
    {
        Assert.Null(CourseAudio.ForDialogue(new DialogueLine("Sofía", "…", "…"), Cast));
    }
}
