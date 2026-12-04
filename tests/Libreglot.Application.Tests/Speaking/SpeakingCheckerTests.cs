using Libreglot.Application.Dictation;
using Libreglot.Application.Speaking;

namespace Libreglot.Application.Tests.Speaking;

public class SpeakingCheckerTests
{
    private readonly SpeakingChecker _checker = new();

    private SpeakingResult Check(string expected, string heard, string lang = "en") => _checker.Check(expected, [heard], lang);

    [Fact]
    public void Exact_speech_scores_100()
    {
        var result = Check("Where have you been all day?", "where have you been all day");

        Assert.True(result.IsPerfect);
        Assert.Equal(6, result.Words.Count);
    }

    [Fact]
    public void Punctuation_and_case_dont_count()
    {
        Assert.True(Check("I like eggs, but I don't like tea.", "I like eggs but I don't like tea").IsPerfect);
        Assert.True(Check("Hello, may I speak to Mr. Ortiz, please?", "hello may I speak to mister Ortiz please").IsPerfect);
    }

    [Fact]
    public void Apostrophes_must_still_be_heard()
    {
        var result = Check("I don't like tea.", "I do like tea");

        Assert.Equal(WordStatus.Misspelled, result.Words.Single(w => w.Expected == "don't").Status);
    }

    [Fact]
    public void Numbers_match_their_words()
    {
        Assert.True(Check("Flight 382 to Portland is delayed.", "flight three hundred eighty two to Portland is delayed").IsPerfect);
        Assert.True(Check("Flight 382 to Portland is delayed.", "Flight 382 to Portland is delayed").IsPerfect);
        Assert.True(Check("I moved into my house on Maple Street in 1975.", "I moved into my house on Maple Street in nineteen seventy five").IsPerfect);
        Assert.True(Check("What happened in 2000?", "what happened in two thousand").IsPerfect);
        Assert.True(Check("C'est son anniversaire, le 15 octobre!", "c'est son anniversaire le quinze octobre", "fr").IsPerfect);
    }

    [Fact]
    public void A_number_is_wrong_when_part_of_it_is_wrong()
    {
        var result = Check("Flight 382 to Portland is delayed.", "flight three hundred eighty to Portland is delayed");

        var flight = result.Words.Single(w => w.Expected == "382");
        Assert.Equal(WordStatus.Misspelled, flight.Status);
        Assert.Equal(6, result.Words.Count);
    }

    [Fact]
    public void Homophones_count_as_the_same_word()
    {
        Assert.True(Check("I want to go too.", "I want two go to").IsPerfect);
        Assert.True(Check("Their car is over there.", "there car is over their").IsPerfect);
    }

    [Fact]
    public void Accents_and_hyphens_are_ignored()
    {
        Assert.True(Check("En français, on dit: j'ai dix-neuf ans.", "en francais on dit j'ai dix neuf ans", "fr").IsPerfect);
        Assert.True(Check("En français, on dit: j'ai dix-neuf ans.", "en français on dit j'ai 19 ans", "fr").IsPerfect);
    }

    [Fact]
    public void Misheard_words_show_what_was_heard()
    {
        var result = Check("I think so.", "I sink so");

        var think = result.Words.Single(w => w.Expected == "think");
        Assert.Equal(WordStatus.Misspelled, think.Status);
        Assert.Equal("sink", think.Typed);
        Assert.Equal(67, result.Score);
    }

    [Fact]
    public void Missing_and_extra_words()
    {
        var result = Check("We are going to be late", "we going to be very late");

        Assert.Single(result.Words, w => w.Status == WordStatus.Missing && w.Expected == "are");
        Assert.Single(result.Words, w => w.Status == WordStatus.Extra && w.Typed == "very");
    }

    [Fact]
    public void Picks_the_closest_alternative()
    {
        var result = _checker.Check("I think so.", ["I sink so", "I think so"], "en");

        Assert.True(result.IsPerfect);
        Assert.Equal("I think so", result.Heard);
    }

    [Fact]
    public void Nothing_heard_scores_zero()
    {
        var result = _checker.Check("Hello there", [], "en");

        Assert.Equal(0, result.Score);
        Assert.All(result.Words, w => Assert.Equal(WordStatus.Missing, w.Status));
    }

    [Fact]
    public void Ampersand_is_said_as_and()
    {
        Assert.True(Check("A B&B is cheaper.", "a B and B is cheaper").IsPerfect);
    }
}
