using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class SentenceBuilderGameTests
{
    private static readonly SentenceExercise Exercise = new("Where do you live?", "¿Dónde vives?", CefrLevel.A1);

    [Fact]
    public void Correct_order_passes()
    {
        Assert.True(SentenceBuilderGame.Check(Exercise, ["Where", "do", "you", "live?"]));
    }

    [Fact]
    public void Ignores_case()
    {
        Assert.True(SentenceBuilderGame.Check(Exercise, ["where", "DO", "you", "live?"]));
    }

    [Fact]
    public void Wrong_order_fails()
    {
        Assert.False(SentenceBuilderGame.Check(Exercise, ["Where", "you", "do", "live?"]));
    }

    [Fact]
    public void Incomplete_answer_fails()
    {
        Assert.False(SentenceBuilderGame.Check(Exercise, ["Where", "do", "you"]));
    }
}
