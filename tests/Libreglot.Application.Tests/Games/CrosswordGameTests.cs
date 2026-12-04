using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class CrosswordGameTests
{
    private static readonly VocabularyWord[] Words =
    [
        Word("apple", "manzana"), Word("bread", "pan"), Word("teacher", "maestro"), Word("ticket", "boleto"),
        Word("milk", "leche"), Word("orange", "naranja"), Word("kitchen", "cocina"), Word("water", "agua"),
        Word("table", "mesa"), Word("chair", "silla"), Word("window", "ventana"), Word("garden", "jardín"),
        Word("ice cream", "helado")
    ];

    private static VocabularyWord Word(string term, string translation) => new(term, translation, "Test", CefrLevel.A1);

    private static CrosswordPuzzle Create(int seed, params VocabularyWord[] words) =>
        new CrosswordGame(null!, null!, new WordSearchGameTests.Seeded(seed)).Create(words.Length == 0 ? Words : words);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(99)]
    public void Places_enough_words_and_each_reads_correctly(int seed)
    {
        var puzzle = Create(seed);

        Assert.InRange(puzzle.Entries.Count, 5, 8);
        Assert.InRange(puzzle.Rows, 1, CrosswordGame.MaxSize);
        Assert.InRange(puzzle.Cols, 1, CrosswordGame.MaxSize);
        foreach (var entry in puzzle.Entries)
        {
            Assert.Equal(entry.Answer, new string(entry.Cells.Select(c => puzzle.Solution(c)!.Value).ToArray()));
            Assert.All(entry.Cells, c => Assert.InRange(c.Row, 0, puzzle.Rows - 1));
            Assert.All(entry.Cells, c => Assert.InRange(c.Col, 0, puzzle.Cols - 1));
        }
        Assert.DoesNotContain(puzzle.Entries, e => e.Word.Term == "ice cream");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public void Every_run_of_letters_is_a_word(int seed)
    {
        // No accidental words: any two letters next to each other belong to the same entry.
        var puzzle = Create(seed);
        var across = puzzle.Across.Select(e => (e.Row, e.Col, e.Length)).ToHashSet();
        var down = puzzle.Down.Select(e => (e.Row, e.Col, e.Length)).ToHashSet();

        foreach (var (run, isAcross) in Runs(puzzle))
            Assert.Contains(run, isAcross ? across : down);

        var letters = puzzle.Entries.Sum(e => e.Length);
        var crossings = puzzle.Cells.Count(c => puzzle.EntriesAt(c).Count() == 2);
        Assert.Equal(puzzle.Cells.Count, letters - crossings);
    }

    [Fact]
    public void Words_cross_each_other()
    {
        var puzzle = Create(4);

        Assert.All(puzzle.Entries, e => Assert.Contains(e.Cells, c => puzzle.EntriesAt(c).Count() == 2));
    }

    [Fact]
    public void Clues_are_numbered_in_reading_order()
    {
        var puzzle = Create(2);
        var numbers = puzzle.Numbers.OrderBy(n => n.Key.Row).ThenBy(n => n.Key.Col).Select(n => n.Value);

        Assert.Equal(Enumerable.Range(1, puzzle.Numbers.Count), numbers);
    }

    [Fact]
    public void Accents_stay_in_the_grid_but_are_optional_when_typing()
    {
        var puzzle = Create(1, Word("café", "café"), Word("élève", "alumno"), Word("frère", "hermano"));
        var cafe = puzzle.Entries.Single(e => e.Word.Term == "café");
        var last = cafe.Cells.Last();

        Assert.Equal("CAFÉ", cafe.Answer);
        Assert.True(puzzle.IsRight(last, 'e'));
        Assert.True(puzzle.IsRight(last, 'É'));
        Assert.False(puzzle.IsRight(last, 'a'));
    }

    private static IEnumerable<((int Row, int Col, int Length) Run, bool Across)> Runs(CrosswordPuzzle puzzle)
    {
        bool Has(int r, int c) => puzzle.Solution(new GridCell(r, c)) is not null;

        for (var r = 0; r < puzzle.Rows; r++)
            for (var c = 0; c < puzzle.Cols; c++)
            {
                if (!Has(r, c)) continue;
                if (!Has(r, c - 1) && Has(r, c + 1))
                {
                    var length = 1;
                    while (Has(r, c + length)) length++;
                    yield return ((r, c, length), true);
                }
                if (!Has(r - 1, c) && Has(r + 1, c))
                {
                    var length = 1;
                    while (Has(r + length, c)) length++;
                    yield return ((r, c, length), false);
                }
            }
    }
}
