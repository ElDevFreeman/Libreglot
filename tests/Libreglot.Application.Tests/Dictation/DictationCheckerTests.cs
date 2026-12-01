using Libreglot.Application.Dictation;

namespace Libreglot.Application.Tests.Dictation;

public class DictationCheckerTests
{
    private readonly DictationChecker _checker = new();

    [Fact]
    public void Exact_match_scores_100()
    {
        var result = _checker.Check("Where have you been all day?", "Where have you been all day?");

        Assert.True(result.IsPerfect);
        Assert.All(result.Words, w => Assert.Equal(WordStatus.Correct, w.Status));
    }

    [Fact]
    public void Ignores_case_punctuation_and_curly_apostrophes()
    {
        var result = _checker.Check("I'm sorry, I didn't catch your name.", "i’m sorry i didn't catch your name");

        Assert.True(result.IsPerfect);
    }

    [Fact]
    public void Missing_word_does_not_shift_following_words()
    {
        var result = _checker.Check("We are going to be late", "We going to be late");

        Assert.Single(result.Words, w => w.Status == WordStatus.Missing && w.Expected == "are");
        Assert.Equal(5, result.Words.Count(w => w.Status == WordStatus.Correct));
    }

    [Fact]
    public void Detects_misspelled_and_extra_words()
    {
        var result = _checker.Check("Don't worry", "Dont worry about it");

        Assert.Equal(WordStatus.Misspelled, result.Words[0].Status);
        Assert.Equal(WordStatus.Correct, result.Words[1].Status);
        Assert.Equal(2, result.Words.Count(w => w.Status == WordStatus.Extra));
        Assert.True(result.Score < 50);
    }

    [Fact]
    public void Empty_answer_scores_zero()
    {
        var result = _checker.Check("Hello there", "");

        Assert.Equal(0, result.Score);
        Assert.All(result.Words, w => Assert.Equal(WordStatus.Missing, w.Status));
    }
}
