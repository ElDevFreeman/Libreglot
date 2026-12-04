using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class TimeAttackGameTests
{
    private static readonly VocabularyWord Today = new("aujourd'hui", "hoy", "Time", CefrLevel.A1, 2);
    private static readonly VocabularyWord Boy = new("garçon", "chico", "People", CefrLevel.A1, 1);
    private static readonly VocabularyWord Sister = new("sœur", "hermana", "Family", CefrLevel.A2, 1);

    [Theory]
    [InlineData("aujourd'hui", true)]
    [InlineData("Aujourd’hui", true)]
    [InlineData("aujourd hui", true)]
    [InlineData("AUJOURDHUI ", true)]
    [InlineData("aujourd", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Ignores_case_accents_and_punctuation(string? answer, bool expected) =>
        Assert.Equal(expected, TimeAttackGame.Check(Today, answer));

    [Theory]
    [InlineData("garcon")]
    [InlineData("Garçon")]
    public void Accents_are_optional(string answer) => Assert.True(TimeAttackGame.Check(Boy, answer));

    [Fact]
    public void Ligatures_can_be_typed_as_two_letters() => Assert.True(TimeAttackGame.Check(Sister, "soeur"));

    [Fact]
    public async Task Round_follows_the_filter()
    {
        var words = await Game(new FakePreferences()).CreateRoundAsync(new PracticeFilter(CefrLevel.A1));

        Assert.Equal([Today, Boy], words);
    }

    [Fact]
    public async Task Keeps_only_the_best_score_per_course()
    {
        var preferences = new FakePreferences();
        var game = Game(preferences);

        Assert.Equal(0, await game.GetBestAsync());
        Assert.True(await game.SaveScoreAsync(7));
        Assert.False(await game.SaveScoreAsync(5));
        Assert.False(await game.SaveScoreAsync(7));

        Assert.Equal(7, await game.GetBestAsync());
        Assert.Equal("7", preferences.Values["time-attack-best:en-es"]);
    }

    private static TimeAttackGame Game(FakePreferences preferences) =>
        new(new TypingGameVocabulary(Today, Boy, Sister), TestCourses.Service(), preferences, new TypingGameRandomizer());
}
