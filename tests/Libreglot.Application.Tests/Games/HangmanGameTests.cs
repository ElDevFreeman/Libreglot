using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class HangmanGameTests
{
    private static HangmanPuzzle Puzzle(string term) => new(new VocabularyWord(term, "x", "Topic", CefrLevel.A1));

    [Fact]
    public void Spaces_apostrophes_and_hyphens_are_shown_from_the_start()
    {
        var puzzle = Puzzle("c'est-à-dire ok");

        Assert.True(puzzle.IsRevealed(1));
        Assert.True(puzzle.IsRevealed(5));
        Assert.True(puzzle.IsRevealed(12));
        Assert.False(puzzle.IsRevealed(0));
    }

    [Fact]
    public void A_plain_letter_reveals_its_accented_forms()
    {
        var puzzle = Puzzle("élève");

        Assert.Equal(GuessOutcome.Hit, puzzle.Guess('e'));

        Assert.True(puzzle.IsRevealed(0));
        Assert.True(puzzle.IsRevealed(2));
        Assert.True(puzzle.IsRevealed(4));
        Assert.False(puzzle.IsRevealed(1));
    }

    [Fact]
    public void Ligatures_are_revealed_by_either_letter()
    {
        var puzzle = Puzzle("sœur");

        puzzle.Guess('o');

        Assert.True(puzzle.IsRevealed(1));
    }

    [Fact]
    public void Guessing_every_letter_wins()
    {
        var puzzle = Puzzle("Tea");

        Assert.Equal(GuessOutcome.Hit, puzzle.Guess('T'));
        puzzle.Guess('e');
        Assert.False(puzzle.IsWon);
        puzzle.Guess('A');

        Assert.True(puzzle.IsWon);
        Assert.Equal(HangmanPuzzle.MaxLives, puzzle.Lives);
        Assert.Equal(GuessOutcome.Ignored, puzzle.Guess('x'));
    }

    [Fact]
    public void Six_misses_lose_and_repeats_cost_nothing()
    {
        var puzzle = Puzzle("tea");

        Assert.Equal(GuessOutcome.Miss, puzzle.Guess('b'));
        Assert.Equal(GuessOutcome.Repeated, puzzle.Guess('B'));
        Assert.Equal(HangmanPuzzle.MaxLives - 1, puzzle.Lives);

        foreach (var letter in "cdfgh") puzzle.Guess(letter);

        Assert.True(puzzle.IsLost);
        Assert.True(puzzle.IsRevealed(0));
    }

    [Fact]
    public void Non_letters_are_ignored()
    {
        var puzzle = Puzzle("tea");

        Assert.Equal(GuessOutcome.Ignored, puzzle.Guess('1'));
        Assert.Equal(GuessOutcome.Ignored, puzzle.Guess('-'));
        Assert.Equal(HangmanPuzzle.MaxLives, puzzle.Lives);
    }

    [Fact]
    public async Task Round_prefers_terms_of_one_or_two_words()
    {
        var game = new HangmanGame(new TypingGameVocabulary(
            new VocabularyWord("good morning", "buenos días", "Greetings", CefrLevel.A1),
            new VocabularyWord("see you later friend", "nos vemos amigo", "Greetings", CefrLevel.A1),
            new VocabularyWord("hi", "hola", "Greetings", CefrLevel.A1),
            new VocabularyWord("apple", "manzana", "Food", CefrLevel.A2)), TestCourses.Service(), new TypingGameRandomizer());

        var round = await game.CreateRoundAsync(new PracticeFilter(CefrLevel.A1));

        Assert.Equal(["good morning"], round.Select(p => p.Word.Term));
    }
}
