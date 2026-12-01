using Libreglot.Application.Dictation;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Dictation;

public class DictationAudioTests
{
    [Fact]
    public void File_name_is_stable_and_depends_on_text_and_speaker()
    {
        var name = DictationAudio.FileName("Hello there.", "ben");

        Assert.Matches("^[0-9a-f]{16}\\.mp3$", name);
        Assert.Equal(name, DictationAudio.FileName(" Hello there. ", "BEN"));
        Assert.NotEqual(name, DictationAudio.FileName("Hello there.", "sofia"));
        Assert.NotEqual(name, DictationAudio.FileName("Hello there!", "ben"));
    }

    [Fact]
    public void Phrases_without_speaker_use_the_narrator()
    {
        var phrase = new DictationPhrase("Hi.", "", "", CefrLevel.A1, speaker: " ");

        Assert.Null(phrase.Speaker);
        Assert.Equal(DictationAudio.FileName("Hi.", "narrator"), DictationAudio.FileName(phrase));
    }
}
