using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Words;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public enum PictureMatchMode
{
    /// <summary>The picture is shown: pick the word.</summary>
    PictureToWord,

    /// <summary>The word is shown: pick its picture.</summary>
    WordToPicture
}

/// <param name="Options">Choices with the right one included. No two share a term, translation or picture.</param>
public sealed record PictureQuestion(VocabularyWord Word, IReadOnlyList<VocabularyWord> Options)
{
    public bool IsCorrect(VocabularyWord option) => ReferenceEquals(option, Word);
}

public sealed class PictureMatchGame(IVocabularyRepository repository, CourseService courses, IRandomizer randomizer)
{
    public async Task<IReadOnlyList<PictureQuestion>> CreateRoundAsync(PracticeFilter filter, int count = 10, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return PictureQuestions.Create(words, filter, count, randomizer);
    }
}

internal static class PictureQuestions
{
    public const int ChoiceCount = 4;

    /// <summary>
    /// Questions about words with a picture, those whose picture shows the word itself first. Distractors come from the
    /// same topic and level when possible (pictures that show their word first) and never share the answer's term,
    /// translation or picture. Questions with fewer than two options are dropped.
    /// </summary>
    public static IReadOnlyList<PictureQuestion> Create(IReadOnlyList<VocabularyWord> pool, PracticeFilter filter, int count, IRandomizer randomizer)
    {
        var pictured = pool.Where(w => w.HasPicture).ToList();
        var candidates = pictured.Where(w => filter.Matches(w.Level, w.Unit)).ToList();

        return randomizer.Shuffle(candidates.Where(w => w.IsExactPicture))
            .Concat(randomizer.Shuffle(candidates.Where(w => !w.IsExactPicture)))
            .DistinctBy(w => Key(w.Term))
            .Take(count)
            .Select(w => new PictureQuestion(w, Options(w, pictured, randomizer)))
            .Where(q => q.Options.Count >= 2)
            .ToList();
    }

    /// <summary>A different word that can't be mistaken for this one, preferring the same topic and level.</summary>
    public static VocabularyWord? Distractor(VocabularyWord word, IReadOnlyList<VocabularyWord> pool, IRandomizer randomizer) =>
        Ranked(word, pool.Where(w => w.HasPicture).ToList(), randomizer).FirstOrDefault();

    private static IReadOnlyList<VocabularyWord> Options(VocabularyWord word, IReadOnlyList<VocabularyWord> pool, IRandomizer randomizer)
    {
        var options = new List<VocabularyWord> { word };
        foreach (var other in Ranked(word, pool, randomizer))
        {
            if (options.Count == ChoiceCount) break;
            if (!options.Any(o => Clashes(o, other))) options.Add(other);
        }

        return randomizer.Shuffle(options);
    }

    private static IEnumerable<VocabularyWord> Ranked(VocabularyWord word, IReadOnlyList<VocabularyWord> pool, IRandomizer randomizer)
    {
        var others = pool.Where(w => !Clashes(w, word)).ToList();
        IEnumerable<VocabularyWord> Group(Func<VocabularyWord, bool> where) =>
            randomizer.Shuffle(others.Where(where)).OrderBy(w => !w.IsExactPicture);

        return Group(w => w.Topic == word.Topic && w.Level == word.Level)
            .Concat(Group(w => w.Level == word.Level))
            .Concat(Group(w => w.Topic == word.Topic))
            .Concat(Group(_ => true));
    }

    private static bool Clashes(VocabularyWord a, VocabularyWord b) =>
        ReferenceEquals(a, b)
        || WordPracticeService.Matches(a.Term, b.Term)
        || WordPracticeService.Matches(a.Translation, b.Translation)
        || a.Image == b.Image;

    private static string Key(string term) => term.Trim().ToLowerInvariant();
}
