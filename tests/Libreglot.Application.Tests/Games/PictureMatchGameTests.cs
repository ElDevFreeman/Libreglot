using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Games;

internal static class PictureGameWords
{
    public static readonly VocabularyWord Apple = new("apple", "manzana", "Food", CefrLevel.A1, 8, "1f34e", exactPicture: true);
    public static readonly VocabularyWord Bread = new("bread", "pan", "Food", CefrLevel.A1, 8, "1f35e", exactPicture: true);
    public static readonly VocabularyWord Cheese = new("cheese", "queso", "Food", CefrLevel.A1, 8, "1f9c0", exactPicture: true);
    public static readonly VocabularyWord Egg = new("egg", "huevo", "Food", CefrLevel.A1, 8, "1f95a", exactPicture: true);
    public static readonly VocabularyWord Car = new("car", "coche", "Travel", CefrLevel.A1, 9, "1f697", exactPicture: true);
    public static readonly VocabularyWord Ticket = new("ticket", "boleto", "Travel", CefrLevel.A2, 1, "1f3ab", exactPicture: true);
    // Same picture as the apple: never offered next to it.
    public static readonly VocabularyWord Fruit = new("fruit", "fruta", "Food", CefrLevel.A1, 8, "1f34e");
    public static readonly VocabularyWord Hobby = new("hobby", "pasatiempo", "Free time", CefrLevel.A1, 8, "1f9f6", "Something you do for fun.");
    public static readonly VocabularyWord Milk = new("milk", "leche", "Food", CefrLevel.A1, 8);

    public static readonly VocabularyWord[] All = [Apple, Bread, Cheese, Egg, Car, Ticket, Fruit, Hobby, Milk];
}

internal sealed class PictureGameVocabulary(IReadOnlyList<VocabularyWord> words) : IVocabularyRepository
{
    public Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default) => Task.FromResult(words);
}

internal sealed class PictureGameRandomizer(int next = 0) : IRandomizer
{
    public int Next(int maxExclusive) => Math.Min(next, maxExclusive - 1);
    public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
}

public class PictureMatchGameTests
{
    private static PictureMatchGame Game(params VocabularyWord[] words) =>
        new(new PictureGameVocabulary(words.Length == 0 ? PictureGameWords.All : words), TestCourses.Service(), new PictureGameRandomizer());

    [Fact]
    public async Task Only_words_with_a_picture_and_exact_ones_first()
    {
        var round = await Game().CreateRoundAsync(PracticeFilter.All);

        Assert.DoesNotContain(round, q => q.Word == PictureGameWords.Milk);
        Assert.Equal(PictureGameWords.Hobby, round[^1].Word);
        Assert.All(round.Take(round.Count - 2), q => Assert.True(q.Word.IsExactPicture));
    }

    [Fact]
    public async Task Options_have_one_answer_and_no_duplicate_pictures()
    {
        var round = await Game().CreateRoundAsync(PracticeFilter.All);
        var apple = Assert.Single(round, q => q.Word == PictureGameWords.Apple);

        Assert.Equal(4, apple.Options.Count);
        Assert.Single(apple.Options, apple.IsCorrect);
        Assert.DoesNotContain(PictureGameWords.Fruit, apple.Options);
        Assert.Equal(apple.Options.Count, apple.Options.Select(o => o.Image).Distinct().Count());
        Assert.Equal(apple.Options.Count, apple.Options.Select(o => o.Term).Distinct().Count());
    }

    [Fact]
    public async Task Distractors_prefer_the_same_topic_and_level()
    {
        var round = await Game().CreateRoundAsync(PracticeFilter.All);
        var apple = Assert.Single(round, q => q.Word == PictureGameWords.Apple);

        Assert.Equal(["apple", "bread", "cheese", "egg"], apple.Options.Select(o => o.Term));
    }

    [Fact]
    public async Task Round_follows_the_filter_but_distractors_can_come_from_anywhere()
    {
        var round = await Game().CreateRoundAsync(new PracticeFilter(CefrLevel.A2));

        var ticket = Assert.Single(round);
        Assert.Equal(PictureGameWords.Ticket, ticket.Word);
        Assert.Equal(4, ticket.Options.Count);
    }

    [Fact]
    public async Task Words_without_any_distractor_are_left_out()
    {
        Assert.Empty(await Game(PictureGameWords.Apple, PictureGameWords.Fruit).CreateRoundAsync(PracticeFilter.All));
    }

    [Fact]
    public async Task Duplicate_terms_are_asked_once()
    {
        var twin = new VocabularyWord("Apple", "manzana", "Food", CefrLevel.A1, 9, "1f34f", exactPicture: true);

        var round = await Game(PictureGameWords.Apple, twin, PictureGameWords.Bread).CreateRoundAsync(PracticeFilter.All);

        Assert.Single(round, q => q.Word.Term.Equals("apple", StringComparison.OrdinalIgnoreCase));
    }
}
