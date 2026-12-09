using Libreglot.Application.Dictation;

namespace Libreglot.Application.Tests.Dictation;

public class DictationSlotLockTests
{
    [Theory]
    [InlineData("Where", "Where")]
    [InlineData("Where", "where")]
    [InlineData("don't", "DON\u2019T")]
    [InlineData("you?", "you")]
    [InlineData("you?", "you?")]
    [InlineData("tea.", "tea")]
    public void Word_is_complete_when_it_matches_ignoring_case_quotes_and_punctuation(string word, string typed)
    {
        Assert.True(DictationService.IsWordComplete(word, typed));
    }

    [Theory]
    [InlineData("Where", "")]
    [InlineData("Where", "Wher")]
    [InlineData("Where", "Wheree")]
    [InlineData("don't", "dont")]
    [InlineData("you?", "yuo")]
    public void Word_is_not_complete_while_partial_or_wrong(string word, string typed)
    {
        Assert.False(DictationService.IsWordComplete(word, typed));
    }

    [Fact]
    public void Next_open_slot_skips_locked_slots()
    {
        bool[] locked = [false, true, true, false];

        Assert.Equal(3, DictationService.NextOpenSlot(locked, 1));
        Assert.Equal(0, DictationService.NextOpenSlot(locked, 0));
    }

    [Fact]
    public void Next_open_slot_wraps_to_an_earlier_open_slot()
    {
        bool[] locked = [false, true, true, true];

        Assert.Equal(0, DictationService.NextOpenSlot(locked, 2));
        Assert.Equal(0, DictationService.NextOpenSlot(locked, 4));
    }

    [Fact]
    public void Next_open_slot_is_null_when_every_slot_is_locked()
    {
        Assert.Null(DictationService.NextOpenSlot([true, true], 0));
        Assert.Null(DictationService.NextOpenSlot([], 0));
    }
}
