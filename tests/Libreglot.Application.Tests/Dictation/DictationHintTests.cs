using Libreglot.Application.Dictation;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Dictation;

public class DictationHintTests
{
    [Fact]
    public void Hint_keeps_first_letter_and_punctuation()
    {
        var phrase = new DictationPhrase("I'm going home.", "", "", CefrLevel.A1);

        Assert.Equal("I'_ g____ h___.", DictationService.BuildHint(phrase));
    }
}
