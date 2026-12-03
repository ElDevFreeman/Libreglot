using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Words;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Words;

public class WordPracticeServiceTests
{
    private static readonly VocabularyWord Apple = new("apple", "manzana", "Food", CefrLevel.A1, 8, "1F34E", "A round fruit.", exactPicture: true);
    private static readonly VocabularyWord Bread = new("bread", "pan", "Food", CefrLevel.A1, 8, "1f35e", exactPicture: true);
    private static readonly VocabularyWord Milk = new("milk", "leche", "Food", CefrLevel.A1, 8);
    private static readonly VocabularyWord Tea = new("tea", "té", "Food", CefrLevel.A1, 9);
    private static readonly VocabularyWord Hello = new("hello", "hola", "Greetings", CefrLevel.A1, 1);
    private static readonly VocabularyWord Ticket = new("ticket", "boleto", "Travel", CefrLevel.A2, 8, "1f3ab", exactPicture: true);
    // A ball of yarn: a hint, not something to name from the picture alone.
    private static readonly VocabularyWord Hobby = new("hobby", "pasatiempo", "Free time", CefrLevel.A1, 8, "1f9f6");

    private static WordPracticeService Service(params VocabularyWord[] words) =>
        new(new FakeVocabulary(words.Length == 0 ? [Apple, Bread, Milk, Tea, Hello, Ticket] : words), TestCourses.Service(), new InOrder());

    [Fact]
    public async Task New_words_only_bring_words_their_picture_shows()
    {
        var words = await Service(Apple, Hobby, Bread, Milk, Tea, Hello, Ticket).CreateNewWordsAsync(PracticeFilter.All);

        Assert.Equal(["apple", "bread", "ticket"], words.Select(w => w.Term));
        Assert.Equal("1f34e", words[0].Image);
    }

    [Fact]
    public async Task New_words_follow_the_filter()
    {
        var words = await Service().CreateNewWordsAsync(new PracticeFilter(CefrLevel.A2));

        Assert.Equal([Ticket], words);
    }

    [Fact]
    public async Task Lesson_quiz_uses_only_the_words_of_its_unit()
    {
        var lesson = new Lesson("unit-8", "Unit 8", "", CefrLevel.A1, LessonCategory.Vocabulary, 8, unit: 8);

        var quiz = await Service().CreateLessonQuizAsync(lesson);

        Assert.Equal(["apple", "bread", "milk"], quiz.Select(e => e.Word.Term));
        Assert.Equal(WordExerciseKind.NameThePicture, quiz[0].Kind);
        Assert.Equal(3, quiz.Select(e => e.Kind).Distinct().Count());
    }

    [Fact]
    public async Task Lesson_quiz_never_asks_to_name_a_hint_picture()
    {
        var lesson = new Lesson("unit-8", "Unit 8", "", CefrLevel.A1, LessonCategory.Vocabulary, 8, unit: 8);

        var quiz = await Service(Hobby, Milk).CreateLessonQuizAsync(lesson);

        Assert.Equal("hobby", quiz[0].Word.Term);
        Assert.NotEqual(WordExerciseKind.NameThePicture, quiz[0].Kind);
    }

    [Fact]
    public async Task Lesson_without_unit_has_no_quiz()
    {
        var lesson = new Lesson("intro", "Intro", "", CefrLevel.A1, LessonCategory.Vocabulary, 1);

        Assert.Empty(await Service().CreateLessonQuizAsync(lesson));
    }

    [Fact]
    public async Task Choices_have_one_right_answer_and_prefer_the_same_unit()
    {
        var drill = await Service().CreateDrillAsync(Apple);
        var choose = Assert.Single(drill, e => e.Kind == WordExerciseKind.ChooseWord);

        Assert.Equal(WordPracticeService.ChoiceCount, choose.Options.Count);
        Assert.Single(choose.Options, o => o == "apple");
        Assert.Contains("bread", choose.Options);
        Assert.Contains("milk", choose.Options);
        Assert.Equal(choose.Options.Count, choose.Options.Distinct().Count());
    }

    [Fact]
    public async Task Drill_ends_writing_the_word_from_memory()
    {
        var drill = await Service().CreateDrillAsync(Apple);

        Assert.Equal([WordExerciseKind.ChooseWord, WordExerciseKind.Unscramble, WordExerciseKind.Spell], drill.Select(e => e.Kind));
        var letters = drill[1].Letters;
        Assert.NotEqual("APPLE", new string([.. letters]));
        Assert.Equal("AELPP", new string([.. letters.Order()]));
    }

    [Theory]
    [InlineData("garçon", "Garcon ", true)]
    [InlineData("sœur", "soeur", true)]
    [InlineData("aujourd'hui", "aujourd’hui", true)]
    [InlineData("chat", "chien", false)]
    [InlineData("chat", null, false)]
    public void Answers_ignore_case_spaces_and_accents(string expected, string? answer, bool right) =>
        Assert.Equal(right, WordPracticeService.Matches(expected, answer));

    [Fact]
    public void Choosing_the_translation_expects_the_translation()
    {
        var exercise = new WordExercise(WordExerciseKind.ChooseTranslation, Apple, ["manzana", "pan"], []);

        Assert.True(WordPracticeService.Check(exercise, "manzana"));
        Assert.False(WordPracticeService.Check(exercise, "apple"));
    }

    private sealed class FakeVocabulary(IReadOnlyList<VocabularyWord> words) : IVocabularyRepository
    {
        public Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default) => Task.FromResult(words);
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }
}
