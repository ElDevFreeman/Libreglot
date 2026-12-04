using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Application.Lessons;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class DialogueBuilderGameTests
{
    private static readonly Lesson Unit1 = new("u1", "Unit 1", "", CefrLevel.A1, LessonCategory.Verbs, 1, 1);
    private static readonly Lesson Unit2 = new("u2", "Unit 2", "", CefrLevel.A1, LessonCategory.Verbs, 2, 2);
    private static readonly Lesson Short = new("u3", "Unit 3", "", CefrLevel.A1, LessonCategory.Verbs, 3, 3);

    private static IReadOnlyList<DialogueLine> Lines(int count) =>
        Enumerable.Range(1, count).Select(i => new DialogueLine(i % 2 == 0 ? "Nora" : "Sofía", $"Line {i}", $"Line {i}")).ToList();

    private static DialogueBuilderGame Game(IRandomizer? randomizer = null) =>
        new(new FakeLessons(new()
        {
            [Unit1] = Lines(12),
            [Unit2] = Lines(4),
            [Short] = Lines(2)
        }), TestCourses.Service(), randomizer ?? new InOrder());

    [Fact]
    public async Task Only_dialogues_with_enough_lines_and_at_most_eight()
    {
        var round = await Game().CreateRoundAsync(PracticeFilter.All);

        Assert.Equal(["u1", "u2"], round.Select(p => p.Lesson.Slug));
        Assert.Equal(DialogueBuilderGame.MaxLines, round[0].Lines.Count);
        Assert.Equal(4, round[1].Lines.Count);
    }

    [Fact]
    public async Task Follows_the_filter()
    {
        var round = await Game().CreateRoundAsync(new PracticeFilter(CefrLevel.A1, 2));

        Assert.Equal("u2", Assert.Single(round).Lesson.Slug);
    }

    [Fact]
    public void Lines_are_never_offered_in_order()
    {
        var puzzle = Game().CreatePuzzle(Unit2, Lines(4));

        Assert.False(DialogueBuilderGame.IsCorrect(puzzle, puzzle.Shuffled));
        Assert.Equal(puzzle.Lines.Select(l => l.Index).Order(), puzzle.Shuffled.Select(l => l.Index).Order());
    }

    [Fact]
    public void Marks_each_line()
    {
        var puzzle = Game().CreatePuzzle(Unit2, Lines(4));
        var answer = new[] { puzzle.Lines[0], puzzle.Lines[2], puzzle.Lines[1], puzzle.Lines[3] };

        Assert.Equal([true, false, false, true], DialogueBuilderGame.Check(puzzle, answer));
        Assert.False(DialogueBuilderGame.IsCorrect(puzzle, answer));
        Assert.True(DialogueBuilderGame.IsCorrect(puzzle, puzzle.Lines));
    }

    [Fact]
    public void Repeated_lines_are_interchangeable()
    {
        var lines = new[] { new DialogueLine("A", "Hi!", "Hi!"), new DialogueLine("B", "Hi!", "Hi!"), new DialogueLine("A", "Hi!", "Hi!"), new DialogueLine("B", "Bye.", "Bye.") };
        var puzzle = Game().CreatePuzzle(Unit2, lines);

        Assert.True(DialogueBuilderGame.IsCorrect(puzzle, [puzzle.Lines[2], puzzle.Lines[1], puzzle.Lines[0], puzzle.Lines[3]]));
    }

    private sealed class FakeLessons(Dictionary<Lesson, IReadOnlyList<DialogueLine>> dialogues) : ILessonRepository
    {
        public Task<IReadOnlyList<Lesson>> GetAllAsync(string courseId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Lesson>>(dialogues.Keys.ToList());

        public Task<Lesson?> GetBySlugAsync(string courseId, string slug, CancellationToken ct = default) =>
            Task.FromResult(dialogues.Keys.FirstOrDefault(l => l.Slug == slug));

        public Task<string?> GetContentHtmlAsync(string courseId, string slug, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);

        public Task<LessonDocument?> GetDocumentAsync(string courseId, string slug, CancellationToken ct = default)
        {
            var lines = dialogues.First(kv => kv.Key.Slug == slug).Value;
            var scene = new LessonSection("la-escena", "La escena", LessonSectionKind.Scene, [new HtmlBlock("<p>Intro</p>"), new DialogueBlock(lines)], []);
            return Task.FromResult<LessonDocument?>(new LessonDocument("Title", "", [scene]));
        }
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }
}
