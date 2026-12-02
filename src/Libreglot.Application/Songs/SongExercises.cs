using Libreglot.Application.Abstractions;
using Libreglot.Application.Words;

namespace Libreglot.Application.Songs;

public enum SongExerciseKind
{
    /// <summary>One word is missing: pick it among four.</summary>
    ChooseWord,

    /// <summary>Some words are missing: type them.</summary>
    FillGaps,

    /// <summary>Type the whole line.</summary>
    WriteLine
}

/// <summary>How the exercises are picked: varied (they change line by line, harder each time the song is completed) or always one kind.</summary>
public enum SongMode
{
    Varied,
    ChooseWord,
    FillGaps,
    WriteLine
}

/// <summary>A piece of the line as shown: a word (maybe hidden) with the spaces and punctuation around it.</summary>
/// <param name="Word">Letters only, what the learner has to write ("don't" for "don't,").</param>
public sealed record LyricToken(string Text, string Word, bool IsGap);

public sealed record SongExercise(SongExerciseKind Kind, LyricLine Line, IReadOnlyList<LyricToken> Tokens, IReadOnlyList<string> Options)
{
    public IEnumerable<LyricToken> Gaps => Tokens.Where(t => t.IsGap);
}

public static class SongExercises
{
    /// <summary>How hard a pass is: 0 the first time through the song, then 1, then 2.</summary>
    public static int Difficulty(int timesCompleted) => Math.Clamp(timesCompleted, 0, 2);

    public static SongExercise Create(LyricLine line, IReadOnlyList<LyricLine> song, SongMode mode, int difficulty, IRandomizer random)
    {
        var words = Tokenize(line.Text);
        var candidates = Enumerable.Range(0, words.Count).Where(i => words[i].Word.Length > 0).ToList();
        if (candidates.Count == 0) return new SongExercise(SongExerciseKind.WriteLine, line, words, []);

        var kind = mode switch
        {
            SongMode.ChooseWord => SongExerciseKind.ChooseWord,
            SongMode.FillGaps => SongExerciseKind.FillGaps,
            SongMode.WriteLine => SongExerciseKind.WriteLine,
            _ => PickKind(difficulty, candidates.Count, random)
        };

        if (kind == SongExerciseKind.WriteLine)
            return new SongExercise(kind, line, words.Select(t => t with { IsGap = t.Word.Length > 0 }).ToList(), []);

        // Longer words carry the meaning; "a", "I" or "the" only when nothing else is left.
        var preferred = candidates.Where(i => words[i].Word.Length >= 3).ToList();
        var pool = random.Shuffle(preferred.Count > 0 ? preferred : candidates);
        var gapCount = kind == SongExerciseKind.ChooseWord
            ? 1
            : Math.Clamp((int)Math.Round(candidates.Count * (difficulty switch { 0 => 0.2, 1 => 0.4, _ => 0.6 })), 1, pool.Count);
        var gaps = pool.Take(gapCount).ToHashSet();
        var tokens = words.Select((t, i) => t with { IsGap = gaps.Contains(i) }).ToList();

        if (kind == SongExerciseKind.FillGaps) return new SongExercise(kind, line, tokens, []);

        var answer = tokens.First(t => t.IsGap).Word;
        var distractors = random.Shuffle(song.SelectMany(l => Tokenize(l.Text)).Select(t => t.Word)
                .Where(w => w.Length >= 2 && !WordPracticeService.Matches(w, answer)))
            .DistinctBy(w => w.ToLowerInvariant())
            .Take(3);
        return new SongExercise(kind, line, tokens, random.Shuffle(distractors.Prepend(answer)));
    }

    /// <summary>Every gap answered right (case, accents and apostrophe style don't count).</summary>
    public static bool Check(SongExercise exercise, IReadOnlyList<string?> answers)
    {
        var gaps = exercise.Gaps.ToList();
        return gaps.Count == answers.Count && gaps.Zip(answers).All(p => IsRight(p.First, p.Second));
    }

    public static bool IsRight(LyricToken gap, string? answer) =>
        WordPracticeService.Matches(gap.Word, Letters(answer ?? ""));

    /// <summary>Splits a line into words, keeping each word's punctuation and the following space for display.</summary>
    public static IReadOnlyList<LyricToken> Tokenize(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(piece => new LyricToken(piece, Letters(piece), false))
            .ToList();

    private static string Letters(string piece)
    {
        var chars = piece.Replace('\u2019', '\'').ToCharArray();
        int start = 0, end = chars.Length;
        while (start < end && !char.IsLetterOrDigit(chars[start])) start++;
        while (end > start && !char.IsLetterOrDigit(chars[end - 1])) end--;
        return new string(chars, start, end - start).Trim();
    }

    // The first pass leans on recognition; later passes ask for more writing.
    private static SongExerciseKind PickKind(int difficulty, int wordCount, IRandomizer random)
    {
        if (wordCount <= 2) return difficulty == 0 ? SongExerciseKind.ChooseWord : SongExerciseKind.WriteLine;
        var roll = random.Next(100);
        var (choose, write) = difficulty switch { 0 => (45, 10), 1 => (20, 25), _ => (0, 40) };
        return roll < choose ? SongExerciseKind.ChooseWord
            : roll >= 100 - write ? SongExerciseKind.WriteLine
            : SongExerciseKind.FillGaps;
    }
}
