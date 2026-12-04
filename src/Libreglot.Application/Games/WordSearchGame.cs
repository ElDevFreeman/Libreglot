using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public readonly record struct GridCell(int Row, int Col);

/// <param name="Letters">The term as it is written in the grid: uppercase, without accents ("ENCHANTE").</param>
/// <param name="DRow">Row step: 0 across, 1 down, -1 up (diagonal up-right).</param>
/// <param name="DCol">Column step: 0 down, 1 otherwise.</param>
public sealed record HiddenWord(VocabularyWord Word, string Letters, int Row, int Col, int DRow, int DCol)
{
    public IEnumerable<GridCell> Cells => Enumerable.Range(0, Letters.Length).Select(i => new GridCell(Row + i * DRow, Col + i * DCol));
}

/// <summary>A word search: the learner finds each hidden word by marking its first and last letter.</summary>
public sealed class WordSearchPuzzle
{
    private readonly char[,] _grid;
    private readonly Dictionary<HiddenWord, IReadOnlyList<GridCell>> _found = [];

    internal WordSearchPuzzle(char[,] grid, IReadOnlyList<HiddenWord> words)
    {
        _grid = grid;
        Words = words;
    }

    public int Size => _grid.GetLength(0);
    public IReadOnlyList<HiddenWord> Words { get; }
    public int FoundCount => _found.Count;
    public bool IsComplete => _found.Count == Words.Count;

    public char this[int row, int col] => _grid[row, col];

    public bool IsFound(HiddenWord word) => _found.ContainsKey(word);

    /// <summary>Where the learner found the word (or where it was hidden, after <see cref="RevealAll"/>).</summary>
    public IReadOnlyList<GridCell>? FoundCells(HiddenWord word) => _found.GetValueOrDefault(word);

    /// <summary>
    /// Marks the word read in a straight line from <paramref name="first"/> to <paramref name="last"/> (either way round),
    /// if it is one of the words not found yet.
    /// </summary>
    public HiddenWord? TryFind(GridCell first, GridCell last)
    {
        var line = Line(first, last);
        if (line is null) return null;

        var forwards = new string(line.Select(c => _grid[c.Row, c.Col]).ToArray());
        var backwards = new string(forwards.Reverse().ToArray());
        var word = Words.FirstOrDefault(w => !_found.ContainsKey(w) && (w.Letters == forwards || w.Letters == backwards));
        if (word is null) return null;

        _found[word] = word.Letters == forwards ? line : line.AsEnumerable().Reverse().ToList();
        return word;
    }

    /// <summary>Gives up: every word left is marked where it was hidden. Returns them.</summary>
    public IReadOnlyList<HiddenWord> RevealAll()
    {
        var missing = Words.Where(w => !_found.ContainsKey(w)).ToList();
        foreach (var word in missing) _found[word] = word.Cells.ToList();
        return missing;
    }

    private List<GridCell>? Line(GridCell first, GridCell last)
    {
        int dr = last.Row - first.Row, dc = last.Col - first.Col;
        if (dr == 0 && dc == 0) return null;
        if (dr != 0 && dc != 0 && Math.Abs(dr) != Math.Abs(dc)) return null;

        var length = Math.Max(Math.Abs(dr), Math.Abs(dc)) + 1;
        int stepR = Math.Sign(dr), stepC = Math.Sign(dc);
        return Enumerable.Range(0, length).Select(i => new GridCell(first.Row + i * stepR, first.Col + i * stepC)).ToList();
    }
}

public sealed class WordSearchGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public const int Size = 10;
    public const int MinLength = 3;

    private static readonly (int DRow, int DCol)[] Directions = [(0, 1), (1, 0), (1, 1), (-1, 1)];

    public async Task<WordSearchPuzzle> CreateAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return Create(randomizer.Shuffle(words.Where(w => filter.Matches(w.Level, w.Unit))), count);
    }

    /// <summary>Hides up to <paramref name="count"/> of the words, in order, skipping those that don't fit.</summary>
    public WordSearchPuzzle Create(IEnumerable<VocabularyWord> candidates, int count = 8, int size = Size)
    {
        var grid = new char[size, size];
        var placed = new List<HiddenWord>();

        foreach (var word in candidates)
        {
            if (placed.Count == count) break;

            var letters = PuzzleLetters.Fold(word.Term.Trim());
            if (letters.Length < MinLength || letters.Length > size || !PuzzleLetters.IsPlain(letters)) continue;
            // One word inside another ("CAT" in "CATS") would make the grid ambiguous; same for repeated clues.
            if (placed.Any(p => p.Letters.Contains(letters) || letters.Contains(p.Letters))) continue;
            if (placed.Any(p => string.Equals(p.Word.Translation.Trim(), word.Translation.Trim(), StringComparison.OrdinalIgnoreCase))) continue;

            var options = Placements(grid, letters).ToList();
            if (options.Count == 0) continue;

            var (row, col, dr, dc) = options[randomizer.Next(options.Count)];
            var hidden = new HiddenWord(word, letters, row, col, dr, dc);
            foreach (var (cell, letter) in hidden.Cells.Zip(letters)) grid[cell.Row, cell.Col] = letter;
            placed.Add(hidden);
        }

        for (var r = 0; r < size; r++)
            for (var c = 0; c < size; c++)
                if (grid[r, c] == default) grid[r, c] = (char)('A' + randomizer.Next(26));

        return new WordSearchPuzzle(grid, placed);
    }

    private static IEnumerable<(int Row, int Col, int DRow, int DCol)> Placements(char[,] grid, string letters)
    {
        var size = grid.GetLength(0);
        foreach (var (dr, dc) in Directions)
            for (var row = 0; row < size; row++)
                for (var col = 0; col < size; col++)
                {
                    int endRow = row + (letters.Length - 1) * dr, endCol = col + (letters.Length - 1) * dc;
                    if (endRow < 0 || endRow >= size || endCol >= size) continue;

                    var fits = true;
                    for (var i = 0; i < letters.Length && fits; i++)
                    {
                        var existing = grid[row + i * dr, col + i * dc];
                        fits = existing == default || existing == letters[i];
                    }
                    if (fits) yield return (row, col, dr, dc);
                }
    }
}
