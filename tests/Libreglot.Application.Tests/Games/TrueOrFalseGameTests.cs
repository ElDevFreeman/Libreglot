using Libreglot.Application.Courses;
using Libreglot.Application.Games;

namespace Libreglot.Application.Tests.Games;
public class TrueOrFalseGameTests
{
    private static TrueOrFalseGame Game(int next) =>
        new(new PictureGameVocabulary(PictureGameWords.All), TestCourses.Service(), new PictureGameRandomizer(next));

    [Fact]
    public async Task True_statements_show_the_word_of_the_picture()
    {
        var round = await Game(0).CreateRoundAsync(PracticeFilter.All);

        Assert.All(round, s => Assert.True(s.IsTrue));
        Assert.True(TrueOrFalseGame.Check(round[0], true));
        Assert.False(TrueOrFalseGame.Check(round[0], false));
    }

    [Fact]
    public async Task False_statements_show_a_word_that_does_not_fit_the_picture()
    {
        var round = await Game(1).CreateRoundAsync(PracticeFilter.All);

        Assert.All(round, s =>
        {
            Assert.False(s.IsTrue);
            Assert.NotEqual(s.Word.Image, s.Shown.Image);
            Assert.NotEqual(s.Word.Term, s.Shown.Term);
        });
        var apple = Assert.Single(round, s => s.Word == PictureGameWords.Apple);
        Assert.Equal(PictureGameWords.Bread, apple.Shown);
        Assert.True(TrueOrFalseGame.Check(apple, false));
    }
}
