using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Speaking;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

/// <summary>Something to say aloud: a word of the vocabulary or a short sentence (exactly one of them is set).</summary>
public sealed record SayItPrompt(VocabularyWord? Word = null, SentenceExercise? Sentence = null)
{
    public string Text => Word?.Term ?? Sentence!.Sentence;
    public string Translation => Word?.Translation ?? Sentence!.Translation;
}

public sealed class SayItGame(
    IVocabularyRepository vocabulary,
    ISentenceRepository sentences,
    CourseService courses,
    IRandomizer randomizer,
    SpeakingChecker checker)
{
    public const int PassingScore = 80;

    /// <summary>Sentences up to this many words; longer ones belong to the pronunciation practice.</summary>
    public const int MaxSentenceWords = 7;

    /// <summary>About half words and half short sentences, mixed.</summary>
    public async Task<IReadOnlyList<SayItPrompt>> CreateRoundAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = randomizer.Shuffle((await vocabulary.GetAllAsync(course.Id, ct)).Where(w => filter.Matches(w.Level, w.Unit)))
            .DistinctBy(w => w.Term.Trim().ToLowerInvariant())
            .Select(w => new SayItPrompt(Word: w))
            .ToList();
        var shortSentences = randomizer.Shuffle((await sentences.GetByLevelAsync(course.Id, filter.Level, ct))
                .Where(s => filter.Matches(s.Level, s.Unit) && s.Words.Count <= MaxSentenceWords))
            .Select(s => new SayItPrompt(Sentence: s))
            .ToList();

        var sentenceCount = Math.Min(shortSentences.Count, Math.Max(count / 2, count - words.Count));
        var picked = shortSentences.Take(sentenceCount).Concat(words.Take(count - sentenceCount));
        return randomizer.Shuffle(picked);
    }

    public SpeakingResult Check(SayItPrompt prompt, IReadOnlyList<string> heard, string language) =>
        checker.Check(prompt.Text, heard, language);
}
