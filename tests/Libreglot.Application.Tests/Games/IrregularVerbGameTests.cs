using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class IrregularVerbGameTests
{
    [Theory]
    [InlineData("was", "been", true)]
    [InlineData("were", "been", true)]
    [InlineData(" WAS ", "Been", true)]
    [InlineData("is", "been", false)]
    public void Accepts_any_listed_alternative(string past, string participle, bool expected)
    {
        var verb = new IrregularVerb("be", "was/were", "been", "ser", CefrLevel.A1);

        Assert.Equal(expected, IrregularVerbGame.Check(verb, past, participle).IsCorrect);
    }

    [Fact]
    public void Reports_each_form_separately()
    {
        var verb = new IrregularVerb("go", "went", "gone", "ir", CefrLevel.A1);

        var result = IrregularVerbGame.Check(verb, "went", "went");

        Assert.True(result.PastSimpleCorrect);
        Assert.False(result.PastParticipleCorrect);
    }
}
