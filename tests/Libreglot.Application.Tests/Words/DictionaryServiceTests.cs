using Libreglot.Application.Abstractions;
using Libreglot.Application.Tests.Games;
using Libreglot.Application.Words;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Words;

public class DictionaryServiceTests
{
    private const string CourseId = "en-es";
    private const string FavoritesKey = "dictionary.favorites.en-es";

    private static readonly VocabularyWord Apple = new("apple", "manzana", "Food", CefrLevel.A1, 8, "1f34e", "A round fruit.");
    private static readonly VocabularyWord Cat = new("cat", "gato", "Animals", CefrLevel.A1, 3);
    private static readonly VocabularyWord Category = new("category", "categoría", "Work", CefrLevel.B1, 2);
    private static readonly VocabularyWord Cafe = new("café", "cafetería", "Places", CefrLevel.A1, 5);
    private static readonly VocabularyWord WildCat = new("wild cat", "gato montés", "Animals", CefrLevel.A2, 4);
    private static readonly VocabularyWord Bobcat = new("bobcat", "lince rojo", "Animals", CefrLevel.B1, 6);

    private static DictionaryService Service(IReadOnlyList<VocabularyWord> words, IReadOnlyList<SentenceExercise>? sentences = null,
        FakePreferences? preferences = null) =>
        new(new TypingGameVocabulary([.. words]), new FakeSentences(sentences ?? []), preferences ?? new FakePreferences());

    private static SentenceExercise Sentence(string text) => new(text, "traducción de " + text, CefrLevel.A1);

    [Fact]
    public async Task Search_matches_the_translation()
    {
        var result = await Service([Apple, Cat]).SearchAsync(CourseId, "Manzana");

        var entry = Assert.Single(result.Words);
        Assert.Same(Apple, entry.Word);
    }

    [Fact]
    public async Task Search_ignores_accents_and_case()
    {
        var service = Service([Apple, Cafe]);

        Assert.Same(Cafe, Assert.Single((await service.SearchAsync(CourseId, "CAFE")).Words).Word);
        Assert.Same(Cafe, Assert.Single((await service.SearchAsync(CourseId, "cafeteria")).Words).Word);
    }

    [Fact]
    public async Task Search_ranks_exact_then_prefix_then_contains()
    {
        var result = await Service([Bobcat, WildCat, Category, Cat, Apple]).SearchAsync(CourseId, "cat");

        Assert.Equal(["cat", "category", "wild cat", "bobcat"], result.Words.Select(e => e.Word.Term));
    }

    [Fact]
    public async Task Examples_contain_the_word_as_a_whole_word()
    {
        var withCat = Sentence("My cat, Tom, sleeps.");
        var endsWithCat = Sentence("I have a CAT.");
        var category = Sentence("Choose a category.");
        var result = await Service([Cat], [withCat, category, endsWithCat]).SearchAsync(CourseId, "cat");

        Assert.Equal([withCat, endsWithCat], Assert.Single(result.Words).Examples);
    }

    [Fact]
    public async Task Examples_are_capped_per_word()
    {
        var sentences = Enumerable.Range(1, 8).Select(i => Sentence($"Apple number {i}.")).ToList();

        var result = await Service([Apple], sentences).SearchAsync(CourseId, "apple");

        Assert.Equal(sentences.Take(DictionaryService.MaxExamples), Assert.Single(result.Words).Examples);
    }

    [Fact]
    public async Task Search_without_vocabulary_match_still_lists_course_sentences()
    {
        var match = Sentence("See you tomorrow!");
        var result = await Service([Apple, Cat], [Sentence("Good morning."), match]).SearchAsync(CourseId, "tomorrow");

        Assert.Empty(result.Words);
        Assert.Equal([match], result.Sentences);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_query_returns_nothing(string query)
    {
        var result = await Service([Apple, Cat], [Sentence("I have a cat.")]).SearchAsync(CourseId, query);

        Assert.Empty(result.Words);
        Assert.Empty(result.Sentences);
    }

    [Fact]
    public async Task Toggling_a_favorite_saves_and_removes_it()
    {
        var preferences = new FakePreferences();
        var service = Service([Apple, Cat], preferences: preferences);

        Assert.True(await service.ToggleFavoriteAsync(CourseId, "apple"));
        Assert.Equal("[\"apple\"]", preferences.Values[FavoritesKey]);
        Assert.True(await service.IsFavoriteAsync(CourseId, "apple"));

        Assert.False(await service.ToggleFavoriteAsync(CourseId, "apple"));
        Assert.Equal("[]", preferences.Values[FavoritesKey]);
        Assert.False(await service.IsFavoriteAsync(CourseId, "apple"));
    }

    [Fact]
    public async Task Favorites_list_the_most_recent_first_and_skip_unknown_words()
    {
        var preferences = new FakePreferences();
        var service = Service([Apple, Cat, Cafe], preferences: preferences);

        await service.ToggleFavoriteAsync(CourseId, "apple");
        await service.ToggleFavoriteAsync(CourseId, "gone");
        await service.ToggleFavoriteAsync(CourseId, "café");

        Assert.Equal([Cafe, Apple], await service.GetFavoritesAsync(CourseId));
    }

    [Fact]
    public async Task Corrupted_favorites_count_as_none()
    {
        var preferences = new FakePreferences();
        preferences.Values[FavoritesKey] = "{not json";
        var service = Service([Apple], preferences: preferences);

        Assert.Empty(await service.GetFavoritesAsync(CourseId));
        Assert.False(await service.IsFavoriteAsync(CourseId, "apple"));
        Assert.True(await service.ToggleFavoriteAsync(CourseId, "apple"));
        Assert.Equal("[\"apple\"]", preferences.Values[FavoritesKey]);
    }

    private sealed class FakeSentences(IReadOnlyList<SentenceExercise> sentences) : ISentenceRepository
    {
        public Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SentenceExercise>>(
                level is null ? sentences : sentences.Where(s => s.Level == level).ToList());
    }
}
