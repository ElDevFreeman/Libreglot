using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public enum MemoryCardSide
{
    /// <summary>Word in the language being learned.</summary>
    Target,

    /// <summary>Translation in the learner's language.</summary>
    Native
}

public sealed class MemoryCard(int id, int pairId, string text, MemoryCardSide side)
{
    public int Id { get; } = id;
    public int PairId { get; } = pairId;
    public string Text { get; } = text;
    public MemoryCardSide Side { get; } = side;
    public bool IsFaceUp { get; internal set; }
    public bool IsMatched { get; internal set; }
}

public enum FlipOutcome
{
    /// <summary>The click was ignored (card already up/matched, or two cards are waiting to be hidden).</summary>
    Ignored,
    FirstCard,
    Match,
    Mismatch
}

/// <summary>
/// State machine for a memory game. After a <see cref="FlipOutcome.Mismatch"/> the UI should
/// wait a moment and then call <see cref="HideMismatch"/>.
/// </summary>
public sealed class MemoryBoard
{
    private MemoryCard? _first;
    private MemoryCard? _second;

    internal MemoryBoard(IReadOnlyList<MemoryCard> cards) => Cards = cards;

    public IReadOnlyList<MemoryCard> Cards { get; }
    public int Moves { get; private set; }
    public int Matches { get; private set; }
    public int TotalPairs => Cards.Count / 2;
    public bool IsComplete => Matches == TotalPairs;
    public bool IsWaitingToHide => _second is not null;

    public FlipOutcome Flip(int cardId)
    {
        var card = Cards.FirstOrDefault(c => c.Id == cardId);
        if (card is null || card.IsFaceUp || card.IsMatched || IsWaitingToHide)
            return FlipOutcome.Ignored;

        card.IsFaceUp = true;

        if (_first is null)
        {
            _first = card;
            return FlipOutcome.FirstCard;
        }

        Moves++;

        if (_first.PairId == card.PairId)
        {
            _first.IsMatched = card.IsMatched = true;
            _first = null;
            Matches++;
            return FlipOutcome.Match;
        }

        _second = card;
        return FlipOutcome.Mismatch;
    }

    public void HideMismatch()
    {
        if (_first is null || _second is null) return;

        _first.IsFaceUp = _second.IsFaceUp = false;
        _first = _second = null;
    }
}

public sealed class MemoryMatchGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<MemoryBoard> CreateBoardAsync(PracticeFilter filter, int pairs = 6, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var all = await repository.GetAllAsync(course.Id, ct);
        // Different words can share a translation; keep one per translation so every pair is unambiguous.
        var words = randomizer.Shuffle(all.Where(w => filter.Matches(w.Level, w.Unit)))
            .DistinctBy(w => w.Translation.Trim().ToLowerInvariant())
            .Take(pairs)
            .ToList();

        var cards = words.SelectMany((w, pairId) => new[]
        {
            (pairId, w.Term, MemoryCardSide.Target),
            (pairId, w.Translation, MemoryCardSide.Native)
        });

        var shuffled = randomizer.Shuffle(cards)
            .Select((c, i) => new MemoryCard(i, c.pairId, c.Item2, c.Item3))
            .ToList();

        return new MemoryBoard(shuffled);
    }

    /// <summary>For tests and custom decks.</summary>
    public static MemoryBoard CreateBoard(IEnumerable<VocabularyWord> words) =>
        new(words.SelectMany((w, pairId) => new[]
            {
                new MemoryCard(pairId * 2, pairId, w.Term, MemoryCardSide.Target),
                new MemoryCard(pairId * 2 + 1, pairId, w.Translation, MemoryCardSide.Native)
            })
            .ToList());
}
