using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <param name="Index">Position of the line in the dialogue.</param>
public sealed record DialoguePiece(int Index, DialogueLine Line);

/// <param name="Lines">The excerpt in its right order.</param>
/// <param name="Shuffled">The same lines, in the order they're offered.</param>
public sealed record DialoguePuzzle(Lesson Lesson, IReadOnlyList<DialoguePiece> Lines, IReadOnlyList<DialoguePiece> Shuffled);

public sealed class DialogueBuilderGame(ILessonRepository repository, CourseService courses, IRandomizer randomizer)
{
    public const int MinLines = 3;
    public const int MaxLines = 8;

    public async Task<IReadOnlyList<DialoguePuzzle>> CreateRoundAsync(PracticeFilter filter, int count = 3, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var lessons = await repository.GetAllAsync(course.Id, ct);

        var puzzles = new List<DialoguePuzzle>();
        foreach (var lesson in randomizer.Shuffle(lessons.Where(l => filter.Matches(l.Level, l.Unit))))
        {
            if (puzzles.Count == count) break;
            var document = await repository.GetDocumentAsync(course.Id, lesson.Slug, ct);
            var dialogue = document?.Sections.SelectMany(s => s.Blocks.OfType<DialogueBlock>())
                .Where(b => b.Lines.Count >= MinLines)
                .MaxBy(b => b.Lines.Count);
            if (dialogue is not null) puzzles.Add(CreatePuzzle(lesson, dialogue.Lines));
        }
        return puzzles;
    }

    /// <summary>A random run of at most <see cref="MaxLines"/> lines, never left in its right order.</summary>
    public DialoguePuzzle CreatePuzzle(Lesson lesson, IReadOnlyList<DialogueLine> dialogue)
    {
        var length = Math.Min(MaxLines, dialogue.Count);
        var start = randomizer.Next(dialogue.Count - length + 1);
        var lines = dialogue.Skip(start).Take(length).Select((l, i) => new DialoguePiece(i, l)).ToList();

        IReadOnlyList<DialoguePiece> shuffled = lines;
        if (lines.Select(l => l.Line.Text).Distinct().Count() > 1)
        {
            for (var attempt = 0; attempt < 20 && IsInOrder(lines, shuffled); attempt++)
                shuffled = randomizer.Shuffle(lines);
            if (IsInOrder(lines, shuffled)) shuffled = [.. lines.Skip(1), lines[0]];
        }
        return new DialoguePuzzle(lesson, lines, shuffled);
    }

    /// <summary>Whether each placed line is the right one. Lines with the same text count as interchangeable.</summary>
    public static IReadOnlyList<bool> Check(DialoguePuzzle puzzle, IReadOnlyList<DialoguePiece> answer) =>
        puzzle.Lines.Select((line, i) => i < answer.Count && Same(line, answer[i])).ToList();

    public static bool IsCorrect(DialoguePuzzle puzzle, IReadOnlyList<DialoguePiece> answer) =>
        answer.Count == puzzle.Lines.Count && Check(puzzle, answer).All(ok => ok);

    private static bool IsInOrder(IReadOnlyList<DialoguePiece> lines, IReadOnlyList<DialoguePiece> order) =>
        lines.Select((l, i) => Same(l, order[i])).All(ok => ok);

    private static bool Same(DialoguePiece a, DialoguePiece b) =>
        a.Index == b.Index || (a.Line.Speaker == b.Line.Speaker && a.Line.Text == b.Line.Text);
}
