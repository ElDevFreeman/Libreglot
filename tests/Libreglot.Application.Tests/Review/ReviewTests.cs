using Libreglot.Application.Abstractions;
using Libreglot.Application.Games;
using Libreglot.Application.Review;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Review;

public class ReviewTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_new_mistake_is_due_right_away()
    {
        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", Start);
        item.Fail(Start);

        Assert.True(item.IsDue(Start));
        Assert.Equal(0, item.IntervalDays);
        Assert.True(item.Ease < ReviewItem.InitialEase);
    }

    [Fact]
    public void Correct_reviews_stretch_the_interval_1_6_then_by_ease()
    {
        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", Start);
        var now = Start;

        item.Pass(now);
        Assert.Equal(1, item.IntervalDays);
        now = item.DueAtUtc;
        item.Pass(now);
        Assert.Equal(6, item.IntervalDays);
        now = item.DueAtUtc;
        item.Pass(now);
        Assert.Equal((int)Math.Round(6 * item.Ease), item.IntervalDays);
        Assert.False(item.IsDue(now));
    }

    [Fact]
    public void Practicing_before_it_is_due_changes_nothing()
    {
        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", Start);
        item.Pass(Start);
        var due = item.DueAtUtc;

        item.Pass(Start.AddHours(1));

        Assert.Equal(due, item.DueAtUtc);
        Assert.Equal(1, item.Repetitions);
    }

    [Fact]
    public void A_lapse_restarts_the_schedule_and_is_counted()
    {
        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", Start);
        item.Pass(Start);
        item.Pass(item.DueAtUtc);

        item.Fail(item.DueAtUtc);

        Assert.Equal(0, item.Repetitions);
        Assert.Equal(1, item.Lapses);
        Assert.True(item.Ease >= ReviewItem.MinimumEase);
    }

    [Fact]
    public void Ease_never_drops_below_the_minimum()
    {
        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", Start);
        for (var i = 0; i < 20; i++) item.Fail(Start);
        Assert.Equal(ReviewItem.MinimumEase, item.Ease);
    }

    [Fact]
    public async Task Only_mistakes_enter_the_queue_and_due_items_come_back_with_their_content()
    {
        var repo = new FakeReviews();
        var time = new MovableTime(Start);
        var service = Service(repo, time);

        await service.RecordAsync(Apple, correct: true);
        Assert.Empty(repo.Items);

        await service.RecordAsync(Apple, correct: false);
        await service.RecordAsync(Sentence, correct: false);

        var summary = await service.GetSummaryAsync();
        Assert.Equal(2, summary.Due);
        var cards = await service.CreateSessionAsync();
        Assert.Equal(2, cards.Count);
        Assert.Same(Apple, cards.Single(c => c.Item.Kind == ReviewKind.Word).Word);
        Assert.Equal(Sentence.Words.Count, cards.Single(c => c.Item.Kind == ReviewKind.Sentence).Sentence!.Tiles.Count);

        foreach (var card in cards) await service.AnswerAsync(card, correct: true);
        Assert.Equal(0, (await service.GetSummaryAsync()).Due);

        time.Now = Start.AddDays(1);
        Assert.Equal(2, (await service.GetSummaryAsync()).Due);
    }

    [Fact]
    public async Task Items_whose_content_disappeared_are_skipped()
    {
        var repo = new FakeReviews();
        var service = Service(repo, new MovableTime(Start));
        await service.RecordAsync(ReviewKind.Word, "removed-word", correct: false);

        Assert.Empty(await service.CreateSessionAsync());
    }

    private static readonly VocabularyWord Apple = new("apple", "manzana", "food", CefrLevel.A1, 1);
    private static readonly SentenceExercise Sentence = new("Where do you live?", "¿Dónde vives?", CefrLevel.A1, 1);

    private static ReviewService Service(FakeReviews repo, TimeProvider time)
    {
        var courses = TestCourses.Service();
        var random = new IdentityRandomizer();
        return new ReviewService(repo, courses,
            new Fixed<VocabularyWord>([Apple]), new Fixed<DictationPhrase>([]), new Fixed<SentenceExercise>([Sentence]),
            new Fixed<IrregularVerb>([]), new SentenceBuilderGame(new Fixed<SentenceExercise>([Sentence]), courses, random), random, time);
    }

    private sealed class MovableTime(DateTime now) : TimeProvider
    {
        public DateTime Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    /// <summary>Reverses instead of shuffling, so sentences never come back in their original order.</summary>
    private sealed class IdentityRandomizer : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.Reverse().ToList();
    }

    private sealed class Fixed<T>(IReadOnlyList<T> items) :
        IVocabularyRepository, IDictationRepository, ISentenceRepository, IIrregularVerbRepository
    {
        Task<IReadOnlyList<VocabularyWord>> IVocabularyRepository.GetAllAsync(string courseId, CancellationToken ct) =>
            Task.FromResult((IReadOnlyList<VocabularyWord>)items);
        Task<IReadOnlyList<IrregularVerb>> IIrregularVerbRepository.GetAllAsync(string courseId, CancellationToken ct) =>
            Task.FromResult((IReadOnlyList<IrregularVerb>)items);
        public Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
            Task.FromResult((IReadOnlyList<DictationPhrase>)items);
        Task<IReadOnlyList<SentenceExercise>> ISentenceRepository.GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct) =>
            Task.FromResult((IReadOnlyList<SentenceExercise>)items);
    }

    private sealed class FakeReviews : IReviewRepository
    {
        public List<ReviewItem> Items { get; } = [];

        public Task<IReadOnlyList<ReviewItem>> GetByCourseAsync(string courseId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReviewItem>>(Items.Where(i => i.CourseId == courseId).ToList());

        public Task<ReviewItem?> FindAsync(string courseId, ReviewKind kind, string key, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(i => i.CourseId == courseId && i.Kind == kind && i.Key == key));

        public Task SaveAsync(ReviewItem item, CancellationToken ct = default)
        {
            if (!Items.Contains(item)) Items.Add(item);
            return Task.CompletedTask;
        }
    }
}
