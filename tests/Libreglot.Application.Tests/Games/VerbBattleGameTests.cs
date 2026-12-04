using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

public class VerbBattleGameTests
{
    private static readonly VerbTense Present = new("present", "Presente", CefrLevel.A1, 1);
    private static readonly VerbTense PasseCompose = new("passe-compose", "Passé composé", CefrLevel.A1, 34);

    private static readonly VerbConjugation Aller = new("aller", "ir", CefrLevel.A1, null, new Dictionary<string, IReadOnlyList<string>>
    {
        ["present"] = ["vais", "vas", "va", "allons", "allez", "vont"],
        ["passe-compose"] = ["suis allé(e)", "es allé(e)", "est allé(e)", "sommes allé(e)s", "êtes allé(e)(s)", "sont allé(e)s"]
    });

    private static readonly VerbConjugation Avoir = new("avoir", "tener", CefrLevel.A1, null, new Dictionary<string, IReadOnlyList<string>>
    {
        ["present"] = ["ai", "as", "a", "avons", "avez", "ont"],
        ["passe-compose"] = ["ai eu", "as eu", "a eu", "avons eu", "avez eu", "ont eu"]
    });

    private static readonly VerbConjugationSet French = new(
        ["je", "tu", "il/elle", "nous", "vous", "ils/elles"], [Present, PasseCompose], [Aller, Avoir],
        new Dictionary<string, string> { ["je"] = "j'" });

    private static VerbQuestion Question(string pronoun, string form, VerbTense? tense = null) => new(Aller, tense ?? PasseCompose, pronoun, form);

    [Theory]
    [InlineData("suis allé")]
    [InlineData("suis allée")]
    [InlineData("  Suis   ALLÉ ")]
    [InlineData("je suis allé")]
    public void Accepts_both_genders_and_the_pronoun(string answer)
    {
        Assert.Equal(VerbAnswer.Correct, VerbBattleGame.Check(Question("je", "suis allé(e)"), answer));
    }

    [Fact]
    public void Missing_accents_are_almost()
    {
        Assert.Equal(VerbAnswer.AccentsOnly, VerbBattleGame.Check(Question("je", "suis allé(e)"), "suis alle"));
        Assert.Equal(VerbAnswer.Wrong, VerbBattleGame.Check(Question("je", "suis allé(e)"), "ai allé"));
        Assert.Equal(VerbAnswer.Wrong, VerbBattleGame.Check(Question("je", "suis allé(e)"), ""));
    }

    [Fact]
    public void Expands_every_optional_ending()
    {
        Assert.Equal(["êtes allé", "êtes allée", "êtes allées", "êtes allés"],
            VerbBattleGame.Accepted("êtes allé(e)(s)").Order(StringComparer.Ordinal));
        Assert.Equal(["was", "were"], VerbBattleGame.Accepted("was/were"));
    }

    [Fact]
    public void Elided_pronoun_can_be_typed()
    {
        var question = new VerbQuestion(Avoir, Present, "j'", "ai");

        Assert.Equal("j'ai", question.Answer);
        Assert.Equal(VerbAnswer.Correct, VerbBattleGame.Check(question, "ai"));
        Assert.Equal(VerbAnswer.Correct, VerbBattleGame.Check(question, "J’ai"));
    }

    [Fact]
    public async Task Round_elides_je_before_a_vowel()
    {
        var round = await Game(French).CreateRoundAsync(PracticeFilter.All, 2);

        // InOrder: first tense, first person, first pronoun.
        Assert.Equal(["je vais", "j'ai"], round.Select(q => q.Answer));
    }

    [Fact]
    public async Task Tenses_not_studied_yet_are_left_out()
    {
        var round = await Game(French, new Random(3)).CreateRoundAsync(new PracticeFilter(CefrLevel.A1, 10), 30);

        Assert.All(round, q => Assert.Equal("present", q.Tense.Id));
    }

    [Fact]
    public async Task Picks_one_pronoun_of_a_shared_slot()
    {
        var round = await Game(French, new Random(7)).CreateRoundAsync(PracticeFilter.All, 50);

        Assert.DoesNotContain(round, q => q.Pronoun.Contains('/'));
        Assert.Contains(round, q => q.Pronoun is "il" or "elle");
    }

    private static VerbBattleGame Game(VerbConjugationSet set, Random? random = null) =>
        new(new FakeConjugations(set), TestCourses.Service(), random is null ? new InOrder() : new Seeded(random));

    private sealed class FakeConjugations(VerbConjugationSet set) : IVerbConjugationRepository
    {
        public Task<VerbConjugationSet> GetAsync(string courseId, CancellationToken ct = default) => Task.FromResult(set);
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }

    private sealed class Seeded(Random random) : IRandomizer
    {
        public int Next(int maxExclusive) => random.Next(maxExclusive);

        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source)
        {
            var items = source.ToArray();
            random.Shuffle(items);
            return items;
        }
    }
}
