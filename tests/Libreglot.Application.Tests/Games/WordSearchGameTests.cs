using Libreglot.Application.Abstractions;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class WordSearchGameTests
{
    private static readonly VocabularyWord[] Words =
    [
        Word("apple", "manzana"), Word("bread", "pan"), Word("enchanté", "encantado"), Word("sœur", "hermana"),
        Word("ticket", "boleto"), Word("milk", "leche"), Word("orange", "naranja"), Word("teacher", "maestro"),
        Word("ice cream", "helado"), Word("no", "no"), Word("kitchen", "cocina")
    ];

    private static VocabularyWord Word(string term, string translation) => new(term, translation, "Test", CefrLevel.A1);

    private static WordSearchPuzzle Create(int seed) => new WordSearchGame(null!, null!, new Seeded(seed)).Create(Words);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(42)]
    public void Every_word_reads_at_its_position_inside_the_grid(int seed)
    {
        var puzzle = Create(seed);

        Assert.Equal(8, puzzle.Words.Count);
        foreach (var word in puzzle.Words)
        {
            var cells = word.Cells.ToList();
            Assert.All(cells, c => Assert.InRange(c.Row, 0, puzzle.Size - 1));
            Assert.All(cells, c => Assert.InRange(c.Col, 0, puzzle.Size - 1));
            Assert.Equal(word.Letters, new string(cells.Select(c => puzzle[c.Row, c.Col]).ToArray()));
            Assert.Contains((word.DRow, word.DCol), new[] { (0, 1), (1, 0), (1, 1), (-1, 1) });
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Words_only_share_cells_with_the_same_letter(int seed)
    {
        var puzzle = Create(seed);
        var letters = new Dictionary<GridCell, char>();

        foreach (var word in puzzle.Words)
            foreach (var (cell, letter) in word.Cells.Zip(word.Letters))
            {
                if (letters.TryGetValue(cell, out var existing)) Assert.Equal(existing, letter);
                letters[cell] = letter;
            }
    }

    [Fact]
    public void Letters_are_plain_uppercase_and_short_or_spaced_terms_are_skipped()
    {
        var puzzle = Create(5);

        Assert.Contains(puzzle.Words, w => w.Letters == "ENCHANTE" && w.Word.Term == "enchanté");
        Assert.Contains(puzzle.Words, w => w.Letters == "SOEUR");
        Assert.DoesNotContain(puzzle.Words, w => w.Word.Term is "ice cream" or "no");
        for (var r = 0; r < puzzle.Size; r++)
            for (var c = 0; c < puzzle.Size; c++)
                Assert.InRange(puzzle[r, c], 'A', 'Z');
    }

    [Fact]
    public void Marking_first_and_last_letter_finds_the_word_either_way()
    {
        var puzzle = Create(3);
        var word = puzzle.Words[0];
        var cells = word.Cells.ToList();

        Assert.Null(puzzle.TryFind(cells[0], cells[^2]));
        Assert.Same(word, puzzle.TryFind(cells[^1], cells[0]));
        Assert.True(puzzle.IsFound(word));
        Assert.Equal(cells, puzzle.FoundCells(word));
        Assert.Null(puzzle.TryFind(cells[0], cells[^1]));
    }

    [Fact]
    public void Giving_up_reveals_the_rest()
    {
        var puzzle = Create(3);
        var first = puzzle.Words[0].Cells.ToList();
        puzzle.TryFind(first[0], first[^1]);

        var revealed = puzzle.RevealAll();

        Assert.Equal(puzzle.Words.Count - 1, revealed.Count);
        Assert.True(puzzle.IsComplete);
        Assert.Equal(1, puzzle.Words.Count - revealed.Count);
    }

    internal sealed class Seeded(int seed) : IRandomizer
    {
        private readonly Random _random = new(seed);

        public int Next(int maxExclusive) => _random.Next(maxExclusive);

        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source)
        {
            var items = source.ToArray();
            _random.Shuffle(items);
            return items;
        }
    }
}
