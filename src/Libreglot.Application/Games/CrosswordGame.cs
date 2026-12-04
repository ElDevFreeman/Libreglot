using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <param name="Answer">The term in uppercase, with its accents ("ENCHANTÉ").</param>
/// <param name="Number">Number of the clue, shared by an across and a down word that start on the same cell.</param>
public sealed record CrosswordEntry(VocabularyWord Word, string Answer, int Row, int Col, bool Across, int Number)
{
    public int Length => Answer.Length;

    public IEnumerable<GridCell> Cells => Enumerable.Range(0, Answer.Length)
        .Select(i => Across ? new GridCell(Row, Col + i) : new GridCell(Row + i, Col));
}

public sealed class CrosswordPuzzle
{
    private readonly Dictionary<GridCell, char> _solution;

    internal CrosswordPuzzle(int rows, int cols, IReadOnlyList<CrosswordEntry> entries)
    {
        Rows = rows;
        Cols = cols;
        Entries = entries;
        _solution = entries.SelectMany(e => e.Cells.Zip(e.Answer)).DistinctBy(p => p.First).ToDictionary(p => p.First, p => p.Second);
        Numbers = entries.GroupBy(e => new GridCell(e.Row, e.Col)).ToDictionary(g => g.Key, g => g.First().Number);
    }

    public int Rows { get; }
    public int Cols { get; }
    public IReadOnlyList<CrosswordEntry> Entries { get; }
    public IReadOnlyCollection<GridCell> Cells => _solution.Keys;
    public IReadOnlyDictionary<GridCell, int> Numbers { get; }

    public IEnumerable<CrosswordEntry> Across => Entries.Where(e => e.Across).OrderBy(e => e.Number);
    public IEnumerable<CrosswordEntry> Down => Entries.Where(e => !e.Across).OrderBy(e => e.Number);

    /// <summary>The letter that goes on the cell, or null for a black square.</summary>
    public char? Solution(GridCell cell) => _solution.TryGetValue(cell, out var letter) ? letter : null;

    public IEnumerable<CrosswordEntry> EntriesAt(GridCell cell) => Entries.Where(e => e.Cells.Contains(cell));

    /// <summary>Accents are optional: "E" is right for "É".</summary>
    public bool IsRight(GridCell cell, char? typed) =>
        typed is { } t && Solution(cell) is { } letter && PuzzleLetters.Same(letter, t);
}

/// <summary>
/// Builds small crosswords greedily: the longest word goes first, then each word is placed where it crosses the most
/// letters already on the grid, never side by side with another word nor touching its ends.
/// </summary>
public sealed class CrosswordGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public const int MaxSize = 11;
    public const int MinLength = 3;

    public async Task<CrosswordPuzzle> CreateAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return Create(randomizer.Shuffle(words.Where(w => filter.Matches(w.Level, w.Unit))), count);
    }

    public CrosswordPuzzle Create(IEnumerable<VocabularyWord> candidates, int count = 8)
    {
        var pool = candidates
            .Select(w => (Word: w, Answer: w.Term.Trim().ToUpperInvariant()))
            .Where(c => c.Answer.Length is >= MinLength and <= MaxSize && c.Answer.All(char.IsLetter))
            .DistinctBy(c => PuzzleLetters.Fold(c.Answer))
            .DistinctBy(c => c.Word.Translation.Trim().ToLowerInvariant())
            .Take(40)
            .OrderByDescending(c => c.Answer.Length)
            .ToList();

        // Each try breaks ties differently; the fullest grid wins.
        Board? best = null;
        for (var attempt = 0; attempt < Attempts && (best is null || best.Placed.Count < count); attempt++)
        {
            var board = Build(pool, count);
            if (best is null || board.Placed.Count > best.Placed.Count) best = board;
        }
        return (best ?? new Board()).ToPuzzle();
    }

    private const int Attempts = 12;

    private Board Build(List<(VocabularyWord Word, string Answer)> pool, int count)
    {
        var board = new Board();
        foreach (var (word, answer) in pool)
        {
            if (board.Placed.Count == count) break;

            if (board.Placed.Count == 0)
            {
                board.Place(word, answer, 0, 0, across: true);
                continue;
            }

            var options = board.Options(answer).ToList();
            if (options.Count == 0) continue;
            var most = options.Max(o => o.Crossings);
            var best = options.Where(o => o.Crossings == most).ToList();
            var (row, col, across, _) = best[randomizer.Next(best.Count)];
            board.Place(word, answer, row, col, across);
        }

        return board;
    }

    private sealed class Board
    {
        private readonly Dictionary<(int Row, int Col), (char Letter, bool Across, bool Down)> _cells = [];

        public List<(VocabularyWord Word, string Answer, int Row, int Col, bool Across)> Placed { get; } = [];

        private int MinRow => _cells.Keys.Min(k => k.Row);
        private int MaxRow => _cells.Keys.Max(k => k.Row);
        private int MinCol => _cells.Keys.Min(k => k.Col);
        private int MaxCol => _cells.Keys.Max(k => k.Col);

        public void Place(VocabularyWord word, string answer, int row, int col, bool across)
        {
            for (var i = 0; i < answer.Length; i++)
            {
                var key = across ? (row, col + i) : (row + i, col);
                var cell = _cells.TryGetValue(key, out var existing) ? existing : (Letter: answer[i], Across: false, Down: false);
                _cells[key] = across ? cell with { Across = true } : cell with { Down = true };
            }
            Placed.Add((word, answer, row, col, across));
        }

        public IEnumerable<(int Row, int Col, bool Across, int Crossings)> Options(string answer)
        {
            var seen = new HashSet<(int, int, bool)>();
            foreach (var ((r, c), cell) in _cells.ToList())
                for (var i = 0; i < answer.Length; i++)
                {
                    if (answer[i] != cell.Letter) continue;
                    // A cell already crossed by a word can't take another one in the same direction.
                    if (!cell.Across && seen.Add((r, c - i, true)) && Crossings(answer, r, c - i, true) is { } a)
                        yield return (r, c - i, true, a);
                    if (!cell.Down && seen.Add((r - i, c, false)) && Crossings(answer, r - i, c, false) is { } d)
                        yield return (r - i, c, false, d);
                }
        }

        /// <summary>How many letters the word would share with the grid there, or null if it doesn't fit.</summary>
        private int? Crossings(string answer, int row, int col, bool across)
        {
            int dr = across ? 0 : 1, dc = across ? 1 : 0;
            if (Occupied(row - dr, col - dc) || Occupied(row + answer.Length * dr, col + answer.Length * dc)) return null;

            var crossings = 0;
            for (var i = 0; i < answer.Length; i++)
            {
                int r = row + i * dr, c = col + i * dc;
                if (_cells.TryGetValue((r, c), out var cell))
                {
                    if (cell.Letter != answer[i] || (across ? cell.Across : cell.Down)) return null;
                    crossings++;
                }
                else if (Occupied(r + dc, c + dr) || Occupied(r - dc, c - dr))
                {
                    return null;
                }
            }
            if (crossings == 0) return null;

            int endRow = row + (answer.Length - 1) * dr, endCol = col + (answer.Length - 1) * dc;
            var height = Math.Max(MaxRow, endRow) - Math.Min(MinRow, row) + 1;
            var width = Math.Max(MaxCol, endCol) - Math.Min(MinCol, col) + 1;
            return height <= MaxSize && width <= MaxSize ? crossings : null;
        }

        private bool Occupied(int row, int col) => _cells.ContainsKey((row, col));

        public CrosswordPuzzle ToPuzzle()
        {
            if (Placed.Count == 0) return new CrosswordPuzzle(0, 0, []);

            int top = MinRow, left = MinCol;
            var starts = Placed.Select(p => (Row: p.Row - top, Col: p.Col - left)).Distinct().OrderBy(s => s.Row).ThenBy(s => s.Col).ToList();
            var entries = Placed
                .Select(p => new CrosswordEntry(p.Word, p.Answer, p.Row - top, p.Col - left, p.Across, starts.IndexOf((p.Row - top, p.Col - left)) + 1))
                .OrderBy(e => e.Number).ThenBy(e => e.Across ? 0 : 1)
                .ToList();
            return new CrosswordPuzzle(MaxRow - top + 1, MaxCol - left + 1, entries);
        }
    }
}
