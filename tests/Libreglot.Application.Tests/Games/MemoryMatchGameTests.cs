using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class MemoryMatchGameTests
{
    [Fact]
    public void Each_pair_has_a_target_and_a_native_card()
    {
        var board = NewBoard();

        Assert.All(board.Cards.GroupBy(c => c.PairId), pair =>
            Assert.Equal([MemoryCardSide.Target, MemoryCardSide.Native], pair.Select(c => c.Side).Order()));
    }

    private static MemoryBoard NewBoard() => MemoryMatchGame.CreateBoard(
    [
        new VocabularyWord("apple", "manzana", "Food", CefrLevel.A1),
        new VocabularyWord("bread", "pan", "Food", CefrLevel.A1),
    ]);

    [Fact]
    public void Matching_pair_stays_face_up()
    {
        var board = NewBoard();

        Assert.Equal(FlipOutcome.FirstCard, board.Flip(0));
        Assert.Equal(FlipOutcome.Match, board.Flip(1));

        Assert.All(board.Cards.Take(2), c => Assert.True(c.IsMatched));
        Assert.Equal(1, board.Moves);
        Assert.Equal(1, board.Matches);
    }

    [Fact]
    public void Mismatch_blocks_flips_until_hidden()
    {
        var board = NewBoard();

        board.Flip(0);
        Assert.Equal(FlipOutcome.Mismatch, board.Flip(2));
        Assert.Equal(FlipOutcome.Ignored, board.Flip(1));

        board.HideMismatch();

        Assert.All(board.Cards, c => Assert.False(c.IsFaceUp));
        Assert.Equal(FlipOutcome.FirstCard, board.Flip(1));
    }

    [Fact]
    public void Flipping_same_card_twice_is_ignored()
    {
        var board = NewBoard();

        board.Flip(0);

        Assert.Equal(FlipOutcome.Ignored, board.Flip(0));
        Assert.Equal(0, board.Moves);
    }

    [Fact]
    public void Board_completes_when_all_pairs_found()
    {
        var board = NewBoard();

        board.Flip(0); board.Flip(1);
        board.Flip(2); board.Flip(3);

        Assert.True(board.IsComplete);
        Assert.Equal(2, board.Moves);
    }
}
