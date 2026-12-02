using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <param name="Index">Position in the shuffled pool, so repeated words ("the", "the") stay distinguishable.</param>
public sealed record WordTile(int Index, string Text);

public sealed record SentencePuzzle(SentenceExercise Exercise, IReadOnlyList<WordTile> Tiles);

public sealed class SentenceBuilderGame(ISentenceRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<SentencePuzzle>> CreateRoundAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var exercises = await repository.GetByLevelAsync(course.Id, filter.Level, ct);
        return randomizer.Shuffle(exercises.Where(e => filter.Matches(e.Level, e.Unit)))
            .Take(count)
            .Select(CreatePuzzle)
            .ToList();
    }

    public SentencePuzzle CreatePuzzle(SentenceExercise exercise) => new(exercise, Scramble(exercise.Words));

    /// <summary>Compares word order only; case and surrounding spaces are ignored, punctuation is kept on the tiles.</summary>
    public static bool Check(SentenceExercise exercise, IEnumerable<string> answer) =>
        exercise.Words.SequenceEqual(answer, StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<WordTile> Scramble(IReadOnlyList<string> words)
    {
        var tiles = words.Select((w, i) => new WordTile(i, w)).ToList();
        if (words.Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2) return tiles;

        IReadOnlyList<WordTile> shuffled;
        do shuffled = randomizer.Shuffle(tiles);
        while (shuffled.Select(t => t.Text).SequenceEqual(words, StringComparer.OrdinalIgnoreCase));

        return shuffled;
    }
}
