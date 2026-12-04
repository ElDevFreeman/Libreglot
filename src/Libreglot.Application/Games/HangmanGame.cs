using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public enum GuessOutcome
{
    Hit,
    Miss,
    Repeated,
    Ignored
}

/// <summary>One word of Hangman. Guesses ignore accents: "e" reveals é, è and ê too.</summary>
public sealed class HangmanPuzzle
{
    public const int MaxLives = 6;

    private readonly HashSet<char> _guessed = [];
    private readonly IReadOnlyList<string> _folded;

    public HangmanPuzzle(VocabularyWord word)
    {
        Word = word;
        _folded = word.Term.Select(c => HangmanGame.Fold(c)).ToList();
    }

    public VocabularyWord Word { get; }
    public int Lives { get; private set; } = MaxLives;
    public IReadOnlyCollection<char> Guessed => _guessed;

    /// <summary>Spaces, apostrophes and hyphens are given away from the start.</summary>
    public static bool IsGuessable(char c) => char.IsLetter(c);

    public bool IsRevealed(int index) =>
        !IsGuessable(Word.Term[index]) || IsWon || IsLost || _folded[index].Any(_guessed.Contains);

    public bool IsWon => Enumerable.Range(0, Word.Term.Length)
        .All(i => !IsGuessable(Word.Term[i]) || _folded[i].Any(_guessed.Contains));

    public bool IsLost => Lives <= 0;
    public bool IsOver => IsWon || IsLost;

    public bool WasGuessed(char letter) => _guessed.Contains(char.ToLowerInvariant(letter));

    public GuessOutcome Guess(char letter)
    {
        if (IsOver) return GuessOutcome.Ignored;
        var folded = HangmanGame.Fold(letter);
        if (folded.Length != 1 || !char.IsAsciiLetter(folded[0])) return GuessOutcome.Ignored;

        var key = folded[0];
        if (!_guessed.Add(key)) return GuessOutcome.Repeated;
        if (_folded.Any(f => f.Contains(key))) return GuessOutcome.Hit;

        Lives--;
        return GuessOutcome.Miss;
    }
}

public sealed class HangmanGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<HangmanPuzzle>> CreateRoundAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        var pool = words.Where(w => filter.Matches(w.Level, w.Unit) && w.Term.Count(char.IsLetter) >= 3)
            .DistinctBy(w => w.Term.ToLowerInvariant())
            .ToList();

        // Terms of one or two words first; longer phrases only if the selection has nothing else.
        var shortTerms = pool.Where(w => w.Term.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 2).ToList();
        return randomizer.Shuffle(shortTerms.Count > 0 ? shortTerms : pool)
            .Take(count)
            .Select(w => new HangmanPuzzle(w))
            .ToList();
    }

    /// <summary>Lowercase base letters of a character: "É" → "e", "œ" → "oe".</summary>
    public static string Fold(char c)
    {
        var lower = char.ToLowerInvariant(c);
        if (lower == 'œ') return "oe";
        if (lower == 'æ') return "ae";

        var sb = new StringBuilder(2);
        foreach (var d in lower.ToString().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark) sb.Append(d);
        return sb.ToString();
    }
}
