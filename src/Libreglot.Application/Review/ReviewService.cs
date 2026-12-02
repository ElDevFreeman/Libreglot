using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Games;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Review;

/// <summary>One thing to review, with the course content it points to (exactly one of them is set).</summary>
public sealed record ReviewCard(
    ReviewItem Item,
    VocabularyWord? Word = null,
    DictationPhrase? Phrase = null,
    SentencePuzzle? Sentence = null,
    IrregularVerb? Verb = null);

/// <param name="Due">Waiting for review now.</param>
/// <param name="Learning">Being reviewed but not learned yet (includes the due ones).</param>
/// <param name="Mastered">Reviewed correctly over several weeks.</param>
/// <param name="NextDueAtUtc">When the next item comes back, if nothing is due now.</param>
public sealed record ReviewSummary(int Due, int Learning, int Mastered, DateTime? NextDueAtUtc);

/// <summary>
/// Smart review: every mistake in the lessons' exercises goes to a queue, and comes back on a spaced schedule
/// (SM-2, see <see cref="ReviewItem"/>) until the learner gets it right over and over.
/// </summary>
public sealed class ReviewService(
    IReviewRepository reviews,
    CourseService courses,
    IVocabularyRepository vocabulary,
    IDictationRepository dictation,
    ISentenceRepository sentences,
    IIrregularVerbRepository verbs,
    SentenceBuilderGame sentenceBuilder,
    IRandomizer randomizer,
    TimeProvider time)
{
    public Task RecordAsync(VocabularyWord word, bool correct, CancellationToken ct = default) =>
        RecordAsync(ReviewKind.Word, word.Term, correct, ct);

    public Task RecordAsync(DictationPhrase phrase, bool correct, CancellationToken ct = default) =>
        RecordAsync(ReviewKind.Phrase, phrase.Text, correct, ct);

    public Task RecordAsync(SentenceExercise sentence, bool correct, CancellationToken ct = default) =>
        RecordAsync(ReviewKind.Sentence, sentence.Sentence, correct, ct);

    public Task RecordAsync(IrregularVerb verb, bool correct, CancellationToken ct = default) =>
        RecordAsync(ReviewKind.Verb, verb.BaseForm, correct, ct);

    /// <summary>A mistake adds the item to the queue (or sends it back to the start); a right answer moves it forward.</summary>
    public async Task RecordAsync(ReviewKind kind, string key, bool correct, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        var item = await reviews.FindAsync(course.Id, kind, key, ct);
        if (item is null)
        {
            if (correct) return;
            item = new ReviewItem(course.Id, kind, key, now);
        }

        if (correct) item.Pass(now);
        else item.Fail(now);
        await reviews.SaveAsync(item, ct);
    }

    public async Task<ReviewSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        var items = await reviews.GetByCourseAsync(course.Id, ct);
        var learning = items.Where(i => !i.IsMastered).ToList();
        return new ReviewSummary(
            items.Count(i => i.IsDue(now)),
            learning.Count,
            items.Count - learning.Count,
            items.Where(i => !i.IsDue(now)).Select(i => (DateTime?)i.DueAtUtc).Min());
    }

    /// <summary>Up to <paramref name="count"/> of the most overdue items, in random order.</summary>
    public async Task<IReadOnlyList<ReviewCard>> CreateSessionAsync(int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var now = time.GetUtcNow().UtcDateTime;
        var due = (await reviews.GetByCourseAsync(course.Id, ct))
            .Where(i => i.IsDue(now))
            .OrderBy(i => i.DueAtUtc)
            .ToList();
        if (due.Count == 0) return [];

        var words = (await vocabulary.GetAllAsync(course.Id, ct)).DistinctBy(w => w.Term).ToDictionary(w => w.Term);
        var phrases = (await dictation.GetByLevelAsync(course.Id, null, ct)).DistinctBy(p => p.Text).ToDictionary(p => p.Text);
        var exercises = (await sentences.GetByLevelAsync(course.Id, null, ct)).DistinctBy(s => s.Sentence).ToDictionary(s => s.Sentence);
        var verbList = (await verbs.GetAllAsync(course.Id, ct)).DistinctBy(v => v.BaseForm).ToDictionary(v => v.BaseForm);

        var cards = new List<ReviewCard>();
        foreach (var item in due)
        {
            // Content can change between versions; items whose word or sentence no longer exists are skipped.
            ReviewCard? card = item.Kind switch
            {
                ReviewKind.Word when words.TryGetValue(item.Key, out var w) => new ReviewCard(item, Word: w),
                ReviewKind.Phrase when phrases.TryGetValue(item.Key, out var p) => new ReviewCard(item, Phrase: p),
                ReviewKind.Sentence when exercises.TryGetValue(item.Key, out var s) => new ReviewCard(item, Sentence: sentenceBuilder.CreatePuzzle(s)),
                ReviewKind.Verb when verbList.TryGetValue(item.Key, out var v) => new ReviewCard(item, Verb: v),
                _ => null
            };
            if (card is not null) cards.Add(card);
            if (cards.Count == count) break;
        }

        return randomizer.Shuffle(cards);
    }

    /// <summary>Saves the answer given in the review session itself.</summary>
    public async Task AnswerAsync(ReviewCard card, bool correct, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (correct) card.Item.Pass(now);
        else card.Item.Fail(now);
        await reviews.SaveAsync(card.Item, ct);
    }
}
