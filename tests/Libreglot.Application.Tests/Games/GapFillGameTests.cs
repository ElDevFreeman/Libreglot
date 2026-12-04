using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class GapFillGameTests
{
    private static readonly SentenceExercise[] Sentences =
    [
        new("She is a teacher.", "Ella es maestra.", CefrLevel.A1, 1),
        new("We have two cats at home.", "Tenemos dos gatos en casa.", CefrLevel.A1, 2),
        new("Tomás likes pizza and coffee.", "A Tomás le gusta la pizza y el café.", CefrLevel.A1, 2),
        new("They went to the beach yesterday.", "Fueron a la playa ayer.", CefrLevel.A2, 1)
    ];

    private static GapFillGame Game(params SentenceExercise[] sentences) =>
        new(new FakeSentences(sentences.Length == 0 ? Sentences : sentences), TestCourses.Service(), new InOrder());

    [Fact]
    public void Blanks_a_grammar_word_and_offers_its_set()
    {
        var question = Game().CreateQuestion(Sentences[0], ["teacher", "pizza", "coffee", "beach"], "en")!;

        Assert.Equal("She", question.Answer);
        Assert.Equal("", question.Before);
        Assert.Equal(" is a teacher.", question.After);
        Assert.Equal(GapFillGame.OptionCount, question.Options.Count);
        Assert.Contains("She", question.Options);
        Assert.All(question.Options, o => Assert.Contains(o, new[] { "She", "He", "It", "They", "We", "You", "I" }));
    }

    [Fact]
    public void Options_are_distinct_and_contain_the_answer()
    {
        var question = Game().CreateQuestion(Sentences[3], ["teacher", "pizza", "coffee", "home"], "en")!;

        Assert.Equal(question.Options.Count, question.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(question.Options, o => GapFillGame.Check(question, o));
        Assert.Equal(question.Exercise.Sentence, question.Before + question.Answer + question.After);
    }

    [Fact]
    public void Content_words_drop_their_punctuation()
    {
        var exercise = new SentenceExercise("Pizza, coffee!", "Pizza, café", CefrLevel.A1);

        var question = Game().CreateQuestion(exercise, ["teacher", "beach", "home", "cats"], "en")!;

        Assert.Equal("Pizza", question.Answer);
        Assert.Equal(", coffee!", question.After);
        Assert.DoesNotContain("coffee", question.Options);
    }

    [Fact]
    public void French_elided_article_is_a_grammar_gap()
    {
        var exercise = new SentenceExercise("J'aime l'appartement.", "Me gusta el departamento.", CefrLevel.A1);

        var question = Game().CreateQuestion(exercise, ["chambre", "maison", "cuisine"], "fr")!;

        Assert.Equal("l'", question.Answer);
        Assert.Equal("appartement.", question.After);
        Assert.Contains("la", question.Options);
    }

    [Fact]
    public async Task Round_follows_the_filter()
    {
        var round = await Game().CreateRoundAsync(new PracticeFilter(CefrLevel.A1, 2));

        Assert.Equal(2, round.Count);
        Assert.All(round, q => Assert.Equal(2, q.Exercise.Unit));
    }

    [Fact]
    public void Check_ignores_case()
    {
        var question = Game().CreateQuestion(Sentences[0], ["teacher", "pizza", "coffee"], "en")!;

        Assert.True(GapFillGame.Check(question, "she"));
        Assert.False(GapFillGame.Check(question, "He"));
    }

    private sealed class FakeSentences(IReadOnlyList<SentenceExercise> sentences) : ISentenceRepository
    {
        public Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SentenceExercise>>(sentences.Where(s => level is null || s.Level == level).ToList());
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }
}
