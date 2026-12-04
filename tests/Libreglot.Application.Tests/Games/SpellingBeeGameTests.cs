using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class SpellingBeeGameTests
{
    private static VocabularyWord Word(string term) => new(term, "x", "Topic", CefrLevel.A1);

    [Theory]
    [InlineData("garçon", "garçon", true)]
    [InlineData("garçon", " Garçon ", true)]
    [InlineData("garçon", "garcon", false)]
    [InlineData("aujourd'hui", "aujourd’hui", true)]
    [InlineData("ice cream", "ice  cream", true)]
    [InlineData("ice cream", "icecream", false)]
    [InlineData("apple", "", false)]
    public void Requires_the_exact_spelling_but_not_the_case(string term, string answer, bool expected) =>
        Assert.Equal(expected, SpellingBeeGame.Check(Word(term), answer).IsCorrect);

    [Fact]
    public void Diff_marks_wrong_missing_and_extra_letters()
    {
        var wrong = SpellingBeeGame.Diff("élève", "eleve");
        Assert.Equal([SpellingStatus.Wrong, SpellingStatus.Correct, SpellingStatus.Wrong, SpellingStatus.Correct, SpellingStatus.Correct],
            wrong.Select(l => l.Status));

        var missing = SpellingBeeGame.Diff("apple", "aple");
        Assert.Single(missing, l => l.Status == SpellingStatus.Missing);
        Assert.Equal(4, missing.Count(l => l.Status == SpellingStatus.Correct));

        var extra = SpellingBeeGame.Diff("tea", "teaa");
        Assert.Single(extra, l => l.Status == SpellingStatus.Extra);
    }

    [Fact]
    public void Diff_ignores_case()
    {
        Assert.All(SpellingBeeGame.Diff("Paris", "paris"), l => Assert.Equal(SpellingStatus.Correct, l.Status));
    }

    [Fact]
    public async Task Round_follows_the_filter_without_repeating_terms()
    {
        var game = new SpellingBeeGame(new TypingGameVocabulary(
            new VocabularyWord("tea", "té", "Food", CefrLevel.A1, 1),
            new VocabularyWord("Tea", "té", "Food", CefrLevel.A1, 1),
            new VocabularyWord("milk", "leche", "Food", CefrLevel.A1, 2)), TestCourses.Service(), new TypingGameRandomizer());

        var round = await game.CreateRoundAsync(new PracticeFilter(CefrLevel.A1, 1));

        Assert.Equal(["tea"], round.Select(w => w.Term));
    }
}
