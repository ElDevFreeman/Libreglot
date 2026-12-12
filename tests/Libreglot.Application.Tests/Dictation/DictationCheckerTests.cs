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
    public void Ignores_case_and_curly_apostrophes_and_quotes()
    {
        var result = _checker.Check("I'm sorry, I didn't say \"tea.\"", "i’m SORRY, i didn't say “tea.”");

        Assert.True(result.IsPerfect);
    }

    [Fact]
    public void Punctuation_counts()
    {
        var result = _checker.Check("I like eggs, but I don't like tea.", "I like eggs but I dont like tea.");

        Assert.Equal(WordStatus.Misspelled, result.Words.Single(w => w.Expected == "eggs,").Status);
        Assert.Equal(WordStatus.Misspelled, result.Words.Single(w => w.Expected == "don't").Status);
    }

    [Fact]
    public void Final_period_of_a_sentence_is_optional()
    {
        Assert.True(_checker.Check("I like eggs, but I don't like tea.", "I like eggs, but I don't like tea").IsPerfect);
        Assert.True(_checker.Check("I'm home. Are you?", "I'm home Are you?").IsPerfect);
        Assert.True(_checker.Check("She said \"no.\"", "She said \"no\"").IsPerfect);
        Assert.False(_checker.Check("Where are you?", "Where are you").IsPerfect);
    }

    [Fact]
    public void Abbreviations_keep_their_periods()
    {
        Assert.False(_checker.Check("Hello, may I speak to Mr. Ortiz, please?", "Hello, may I speak to Mr Ortiz, please?").IsPerfect);
        Assert.False(_checker.Check("It's nine a.m.", "It's nine am").IsPerfect);
        Assert.True(_checker.Check("It's nine a.m.", "It's nine a.m.").IsPerfect);
    }

    [Fact]
    public void Loose_punctuation_is_not_an_extra_word()
    {
        var result = _checker.Check("Bonjour, Lyon !", "Bonjour, Lyon!");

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
    public void Punctuation_can_be_made_optional_without_ignoring_apostrophes()
    {
        Assert.True(_checker.Check("Yes, I like eggs. Do you?", "yes I like eggs do you", ignorePunctuation: true).IsPerfect);
        Assert.False(_checker.Check("I don't know.", "I dont know", ignorePunctuation: true).IsPerfect);
        Assert.False(_checker.Check("Yes, I like eggs.", "yes I like eggs").IsPerfect);
    }

    [Fact]
    public void Empty_answer_scores_zero()
    {
        var result = _checker.Check("Hello there", "");

        Assert.Equal(0, result.Score);
        Assert.All(result.Words, w => Assert.Equal(WordStatus.Missing, w.Status));
    }
}
