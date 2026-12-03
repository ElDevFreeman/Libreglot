using Libreglot.Application.Dictation;

namespace Libreglot.Application.Tests.Dictation;

public class LiveFeedbackTests
{
    private static string Marks(string expected, string typed) =>
        new(LiveFeedback.Compare(expected, typed).Select(c => c.Status switch
        {
            CharStatus.Correct => '+',
            CharStatus.Wrong => 'x',
            _ => ' '
        }).ToArray());

    [Fact]
    public void Half_typed_word_is_all_correct()
    {
        Assert.Equal("+++", Marks("Where are you?", "Whe"));
    }

    [Fact]
    public void Wrong_letters_are_marked_in_place()
    {
        Assert.Equal("++x++ +++", Marks("Where are you?", "Whare are"));
    }

    [Fact]
    public void Case_and_curly_apostrophes_are_ignored()
    {
        Assert.Equal("+ +++++ +++++", Marks("I don't know.", "i DON\u2019T know."));
    }

    [Fact]
    public void Punctuation_is_checked()
    {
        Assert.Equal("+ ++++ +++++ +++ + +++++ ++++ ++++", Marks("I like eggs, but I don't like tea.", "I like eggs, but I don't like tea."));
        Assert.Equal("++++x", Marks("eggs, but", "eggs."));
        Assert.Equal("+++ ++++x", Marks("say \"tea.\"", "say \u201Ctea!"));
    }

    [Fact]
    public void Final_period_is_optional()
    {
        Assert.Equal("+++", Marks("tea.", "tea"));
        Assert.Equal("++++", Marks("tea", "tea."));
        Assert.Equal("+++", Marks("Hi.", "hi."));
    }

    [Fact]
    public void Extra_letters_and_extra_words_are_wrong()
    {
        Assert.Equal("+++x", Marks("You", "Youu"));
        Assert.Equal("+++ xxx", Marks("You", "You too"));
    }
}
