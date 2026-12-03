using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Words;

public enum WordExerciseKind
{
    /// <summary>Picture and clue in the target language: type the word.</summary>
    NameThePicture,

    /// <summary>The word: pick its translation.</summary>
    ChooseTranslation,

    /// <summary>The translation (and picture): pick the word.</summary>
    ChooseWord,

    /// <summary>The translation: put the scrambled letters in order.</summary>
    Unscramble,

    /// <summary>The translation: type the word.</summary>
    Spell
}

/// <param name="Options">Choices for the multiple-choice kinds, the right one included.</param>
/// <param name="Letters">Scrambled letters for <see cref="WordExerciseKind.Unscramble"/>.</param>
public sealed record WordExercise(WordExerciseKind Kind, VocabularyWord Word, IReadOnlyList<string> Options, IReadOnlyList<char> Letters)
{
    /// <summary>What a right answer looks like (the translation when choosing it, otherwise the word).</summary>
    public string Answer => Kind == WordExerciseKind.ChooseTranslation ? Word.Translation : Word.Term;
}

/// <summary>
/// Vocabulary practice: learning new words from a picture, and the short quiz at the end of each lesson.
/// </summary>
public sealed class WordPracticeService(IVocabularyRepository vocabulary, CourseService courses, IRandomizer randomizer)
{
    public const int ChoiceCount = 4;

    /// <summary>Words whose picture shows them (they are guessed from it first), in random order.</summary>
    public async Task<IReadOnlyList<VocabularyWord>> CreateNewWordsAsync(PracticeFilter filter, int count = 8, CancellationToken ct = default)
    {
        var words = await GetWordsAsync(ct);
        return randomizer.Shuffle(words.Where(w => w.IsExactPicture && filter.Matches(w.Level, w.Unit)))
            .DistinctBy(w => w.Term)
            .Take(count)
            .ToList();
    }

    public async Task<WordExercise> CreatePictureExerciseAsync(VocabularyWord word, CancellationToken ct = default) =>
        Create(WordExerciseKind.NameThePicture, word, await GetWordsAsync(ct));

    /// <summary>After a word the learner didn't know: recognize it, put it together, then write it from memory.</summary>
    public async Task<IReadOnlyList<WordExercise>> CreateDrillAsync(VocabularyWord word, CancellationToken ct = default)
    {
        var pool = await GetWordsAsync(ct);
        return
        [
            Create(WordExerciseKind.ChooseWord, word, pool),
            Create(WordExerciseKind.Unscramble, word, pool),
            Create(WordExerciseKind.Spell, word, pool)
        ];
    }

    /// <summary>
    /// One exercise per word of the lesson's unit, mixing the kinds so each word is seen from a different side.
    /// Empty when the lesson has no unit or the unit has no words.
    /// </summary>
    public async Task<IReadOnlyList<WordExercise>> CreateLessonQuizAsync(Lesson lesson, int count = 8, CancellationToken ct = default)
    {
        if (lesson.Unit is null) return [];

        var pool = await GetWordsAsync(ct);
        var words = randomizer.Shuffle(pool.Where(w => w.Level == lesson.Level && w.Unit == lesson.Unit))
            .DistinctBy(w => w.Term)
            .Take(count)
            .ToList();

        WordExerciseKind[] rotation = [WordExerciseKind.ChooseTranslation, WordExerciseKind.ChooseWord, WordExerciseKind.Unscramble, WordExerciseKind.Spell];
        return words
            .Select((w, i) => Create(w.IsExactPicture && i % 3 == 0 ? WordExerciseKind.NameThePicture : rotation[i % rotation.Length], w, pool))
            .ToList();
    }

    /// <summary>Case, extra spaces and accents don't count: "garcon" is accepted for "garçon" (the right spelling is shown anyway).</summary>
    public static bool Check(WordExercise exercise, string? answer) => Matches(exercise.Answer, answer);

    public static bool Matches(string expected, string? answer) =>
        answer is not null && Normalize(expected) == Normalize(answer);

    internal WordExercise Create(WordExerciseKind kind, VocabularyWord word, IReadOnlyList<VocabularyWord> pool) => kind switch
    {
        WordExerciseKind.ChooseTranslation => new(kind, word, Choices(word, pool, w => w.Translation), []),
        WordExerciseKind.ChooseWord => new(kind, word, Choices(word, pool, w => w.Term), []),
        WordExerciseKind.Unscramble => new(kind, word, [], Scramble(word.Term)),
        _ => new(kind, word, [], [])
    };

    private async Task<IReadOnlyList<VocabularyWord>> GetWordsAsync(CancellationToken ct)
    {
        var course = await courses.GetCurrentAsync(ct);
        return await vocabulary.GetAllAsync(course.Id, ct);
    }

    // Distractors from the same unit first (the learner just saw them), then the same topic, then anything.
    // None shares the word's term or translation, so there is a single right answer.
    private IReadOnlyList<string> Choices(VocabularyWord word, IReadOnlyList<VocabularyWord> pool, Func<VocabularyWord, string> text)
    {
        var right = text(word);
        var others = pool.Where(w => !Matches(w.Term, word.Term) && !Matches(w.Translation, word.Translation)).ToList();
        var ranked = randomizer.Shuffle(others.Where(w => w.Level == word.Level && w.Unit is not null && w.Unit == word.Unit))
            .Concat(randomizer.Shuffle(others.Where(w => w.Topic == word.Topic)))
            .Concat(randomizer.Shuffle(others));

        var choices = new List<string> { right };
        foreach (var option in ranked.Select(text))
        {
            if (choices.Count == ChoiceCount) break;
            if (!choices.Any(c => Matches(c, option))) choices.Add(option);
        }

        return randomizer.Shuffle(choices);
    }

    private IReadOnlyList<char> Scramble(string term)
    {
        var letters = term.ToUpperInvariant().ToCharArray();
        if (letters.Distinct().Count() < 2) return letters;

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var shuffled = randomizer.Shuffle(letters);
            if (!shuffled.SequenceEqual(letters)) return shuffled;
        }

        // The randomizer keeps returning the word in order: rotate it, which always changes a word with two different letters.
        return [.. letters.Skip(1), letters[0]];
    }

    private static string Normalize(string text)
    {
        var decomposed = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Replace('’', '\'')
            .Replace("œ", "oe").Replace("Œ", "OE").Replace("æ", "ae").Replace("Æ", "AE")
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
