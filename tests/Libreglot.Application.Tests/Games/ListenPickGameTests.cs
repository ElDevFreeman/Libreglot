using Libreglot.Application.Courses;
using Libreglot.Application.Games;

namespace Libreglot.Application.Tests.Games;
public class ListenPickGameTests
{
    [Fact]
    public async Task Each_word_comes_with_picture_options()
    {
        var game = new ListenPickGame(new PictureGameVocabulary(PictureGameWords.All), TestCourses.Service(), new PictureGameRandomizer());

        var round = await game.CreateRoundAsync(PracticeFilter.All, count: 3);

        Assert.Equal(3, round.Count);
        Assert.All(round, q =>
        {
            Assert.Contains(q.Word, q.Options);
            Assert.All(q.Options, o => Assert.True(o.HasPicture));
        });
    }
}
