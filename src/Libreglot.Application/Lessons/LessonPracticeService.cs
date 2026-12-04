using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Words;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Lessons;

public enum LessonQuestionKind
{
    /// <summary>Pick the right option.</summary>
    Choose,

    /// <summary>Type the answer.</summary>
    Write,

    /// <summary>Put the words of a sentence in order (<see cref="LessonQuestion.Options"/> are the shuffled words).</summary>
    Order
}

/// <param name="Instruction">What to do ("Completa la frase").</param>
/// <param name="Prompt">What is asked: a word, a translation, or the sentence when there is no gap.</param>
/// <param name="Before">With <paramref name="After"/>: the sentence around the gap to fill.</param>
/// <param name="Speak">Text to read aloud in the course's language, if any.</param>
/// <param name="Word">The vocabulary word behind the question, so a mistake goes to the review queue.</param>
public sealed record LessonQuestion(
    LessonQuestionKind Kind,
    string Instruction,
    string Prompt,
    string Answer,
    IReadOnlyList<string> Options,
    string? Before = null,
    string? After = null,
    string? Image = null,
    string? Speak = null,
    VocabularyWord? Word = null)
{
    public bool HasGap => Before is not null || After is not null;
    public string FullText => HasGap ? $"{Before}{Answer}{After}" : Answer;
}

/// <summary>
/// Exercises made from what a lesson shows: the scene's lines, the grammar examples, the vocabulary and phrases.
/// They can be made for one section (to practice right after reading it) or mixed for the whole lesson.
/// </summary>
public sealed partial class LessonPracticeService(IVocabularyRepository vocabulary, ILessonPictureRepository lessonPictures,
    CourseService courses, IRandomizer randomizer)
{
    public const int SectionCount = 6;
    public const int LessonCount = 10;

    public static bool CanPractice(LessonSection section) => section.Kind switch
    {
        LessonSectionKind.Scene => section.Dialogue.Count(l => Words(l.Text).Length is >= 3 and <= 12) >= 2,
        LessonSectionKind.Vocabulary or LessonSectionKind.Phrases => section.Phrases.Count >= 2,
        LessonSectionKind.Grammar or LessonSectionKind.Pronunciation => section.Examples.Count >= 2,
        _ => false
    };

    public async Task<IReadOnlyList<LessonQuestion>> CreateForSectionAsync(LessonSection section,
        int count = SectionCount, CancellationToken ct = default)
    {
        var pictures = await GetPicturesAsync(ct);
        return randomizer.Shuffle(Questions(section, pictures)).Take(count).ToList();
    }

    /// <summary>A mix from every section, plus the unit's vocabulary words (with their pictures).</summary>
    public async Task<IReadOnlyList<LessonQuestion>> CreateForLessonAsync(Lesson lesson, LessonDocument document,
        int count = LessonCount, CancellationToken ct = default)
    {
        var pictures = await GetPicturesAsync(ct);
        var perSection = document.Sections.Where(CanPractice)
            .Select(s => new Queue<LessonQuestion>(randomizer.Shuffle(Questions(s, pictures))))
            .ToList();

        if (lesson.Unit is not null)
        {
            var words = pictures.Words.Where(w => w.Level == lesson.Level && w.Unit == lesson.Unit).DistinctBy(w => w.Term).ToList();
            if (words.Count >= 2) perSection.Add(new Queue<LessonQuestion>(randomizer.Shuffle(WordQuestions(words, pictures.Words))));
        }

        // Round robin, so every part of the lesson is in the mix.
        var picked = new List<LessonQuestion>();
        while (picked.Count < count && perSection.Any(q => q.Count > 0))
            foreach (var queue in perSection.Where(q => q.Count > 0))
            {
                if (picked.Count == count) break;
                picked.Add(queue.Dequeue());
            }

        return randomizer.Shuffle(picked);
    }

    /// <summary>The picture of each term of the lesson's tables that has one.</summary>
    public async Task<IReadOnlyDictionary<string, LessonPicture>> GetPicturesAsync(LessonDocument document, CancellationToken ct = default)
    {
        var pictures = await GetPicturesAsync(ct);
        var result = new Dictionary<string, LessonPicture>();
        foreach (var phrase in document.Sections.SelectMany(s => s.Phrases))
            if (pictures.Lesson.Find(phrase) is { } picture) result.TryAdd(phrase.Term, picture);
        return result;
    }

    /// <summary>
    /// Case, accents and punctuation don't count, and a longer answer that holds the expected one is accepted when that
    /// one is several words long ("Can you tell me where the gym is?" for "where the gym is").
    /// </summary>
    public static bool Matches(IEnumerable<string> accepted, string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return false;
        var given = Loose(answer);
        foreach (var expected in accepted.Select(Loose))
        {
            if (expected == "") continue;
            if (given == expected) return true;
            if (expected.Split(' ').Length >= 3 && $" {given} ".Contains($" {expected} ")) return true;
        }
        return false;
    }

    public static bool Check(LessonQuestion question, string? answer) =>
        question.Kind == LessonQuestionKind.Order
            ? Loose(answer ?? "") == Loose(question.Answer)
            : Matches([question.Answer], answer);

    private static string Loose(string text)
    {
        var s = PunctuationRegex().Replace(text.Replace('’', '\'').Replace("…", " ").Replace("·", " "), " ");
        var folded = new System.Text.StringBuilder();
        foreach (var c in s.Normalize(System.Text.NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                folded.Append(char.ToLowerInvariant(c));
        return string.Join(' ', folded.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // ---- Generators ----

    private sealed record Pictures(IReadOnlyList<VocabularyWord> Words, IReadOnlyDictionary<string, VocabularyWord> ByTerm, LessonPictures Lesson);

    private async Task<Pictures> GetPicturesAsync(CancellationToken ct)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await vocabulary.GetAllAsync(course.Id, ct);
        var byTerm = words.Where(w => w.HasPicture)
            .GroupBy(w => w.Term.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(w => w.IsExactPicture).First());
        var others = new List<VocabularyWord>();
        foreach (var other in (await courses.GetAllAsync(ct)).Where(c => c.Id != course.Id && c.Native.Code == course.Native.Code))
            others.AddRange(await vocabulary.GetAllAsync(other.Id, ct));
        var lesson = new LessonPictures(await lessonPictures.GetAllAsync(course.Id, ct), words, others);
        return new Pictures(words, byTerm, lesson);
    }

    private IEnumerable<LessonQuestion> Questions(LessonSection section, Pictures pictures) => section.Kind switch
    {
        LessonSectionKind.Scene => SceneQuestions(section),
        LessonSectionKind.Vocabulary or LessonSectionKind.Phrases => PhraseQuestions(section.Phrases, pictures),
        LessonSectionKind.Grammar or LessonSectionKind.Pronunciation => ExampleQuestions(section.Examples, pictures),
        _ => []
    };

    private IEnumerable<LessonQuestion> SceneQuestions(LessonSection section)
    {
        var lines = section.Dialogue.Where(l => Words(l.Text).Length is >= 3 and <= 12).ToList();
        var allWords = lines.SelectMany(l => Words(l.Text)).Select(TrimWord).Where(w => w.Length >= 3).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var words = Words(line.Text);
            if (i % 2 == 0)
            {
                yield return new LessonQuestion(LessonQuestionKind.Order, $"Ordena lo que dice {line.Speaker}", line.Speaker,
                    line.Text, Scramble(words), Speak: line.Text);
                continue;
            }

            // The longest word of the line is the gap, the options are other words of the scene.
            var target = words.Select((w, index) => (Word: TrimWord(w), index)).Where(w => w.Word.Length >= 3)
                .OrderByDescending(w => w.Word.Length).FirstOrDefault();
            if (target.Word is null) continue;

            var (before, after) = Around(line.Text, words, target.index, target.Word);
            var options = Options(target.Word, allWords);
            if (options.Count < 2) continue;
            yield return new LessonQuestion(LessonQuestionKind.Choose, $"Completa lo que dice {line.Speaker}", line.Speaker,
                target.Word, options, before, after, Speak: line.Text);
        }
    }

    private IEnumerable<LessonQuestion> PhraseQuestions(IReadOnlyList<LessonPhrase> phrases, Pictures pictures)
    {
        var usable = phrases.Where(p => p.Term != "" && p.Translation != "").ToList();
        for (var i = 0; i < usable.Count; i++)
        {
            var phrase = usable[i];
            var picture = pictures.Lesson.Find(phrase);
            var term = Alternatives(phrase.Term)[0];
            if (i % 3 == 2 && Words(term).Length <= 4)
            {
                yield return new LessonQuestion(LessonQuestionKind.Write, "Escríbelo en el idioma que aprendes", phrase.Translation,
                    term, [], Image: picture?.Image, Speak: term, Word: picture?.Word);
            }
            else if (i % 3 == 1)
            {
                yield return new LessonQuestion(LessonQuestionKind.Choose, "¿Cómo se dice…?", phrase.Translation, phrase.Term,
                    Options(phrase.Term, usable.Select(p => p.Term).ToList()), Image: picture?.Image, Speak: phrase.Term, Word: picture?.Word);
            }
            else
            {
                yield return new LessonQuestion(LessonQuestionKind.Choose, "¿Qué significa?", phrase.Term, phrase.Translation,
                    Options(phrase.Translation, usable.Select(p => p.Translation).ToList()), Image: picture?.Image, Speak: phrase.Term, Word: picture?.Word);
            }
        }
    }

    private IEnumerable<LessonQuestion> WordQuestions(IReadOnlyList<VocabularyWord> words, IReadOnlyList<VocabularyWord> pool)
    {
        foreach (var word in words)
        {
            var image = word.Image;
            yield return word.IsExactPicture
                ? new LessonQuestion(LessonQuestionKind.Write, "¿Qué es?", word.Description ?? word.Translation, word.Term, [],
                    Image: image, Speak: word.Term, Word: word)
                : new LessonQuestion(LessonQuestionKind.Choose, "¿Qué significa?", word.Term, word.Translation,
                    Options(word.Translation, pool.Where(w => w.Unit == word.Unit && w.Level == word.Level).Select(w => w.Translation).ToList()),
                    Image: image, Speak: word.Term, Word: word);
        }
    }

    private IEnumerable<LessonQuestion> ExampleQuestions(IReadOnlyList<LessonExample> examples, Pictures pictures)
    {
        var gaps = examples.Select(e => e.Gap).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        for (var i = 0; i < examples.Count; i++)
        {
            var example = examples[i];
            var picture = PictureIn(example.Text, pictures);
            var options = Options(example.Gap, gaps);
            if (options.Count >= 2 && i % 3 != 2)
                yield return new LessonQuestion(LessonQuestionKind.Choose, "Completa la frase", example.Text, example.Gap, options,
                    example.Before, example.After, picture?.Image, example.Text);
            else
                yield return new LessonQuestion(LessonQuestionKind.Write, "Escribe lo que falta", example.Text, example.Gap, [],
                    example.Before, example.After, picture?.Image, example.Text);
        }
    }

    // ---- Helpers ----

    private IReadOnlyList<string> Options(string right, IReadOnlyList<string> pool)
    {
        var choices = new List<string> { right };
        foreach (var option in randomizer.Shuffle(pool))
        {
            if (choices.Count == WordPracticeService.ChoiceCount) break;
            if (!choices.Any(c => string.Equals(Loose(c), Loose(option), StringComparison.Ordinal))) choices.Add(option);
        }
        return randomizer.Shuffle(choices);
    }

    private IReadOnlyList<string> Scramble(string[] words)
    {
        if (words.Distinct().Count() < 2) return words;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var shuffled = randomizer.Shuffle(words);
            if (!shuffled.SequenceEqual(words)) return shuffled;
        }
        return [.. words.Skip(1), words[0]];
    }

    private static (string Before, string After) Around(string text, string[] words, int index, string word)
    {
        // Rebuild from the words so the gap lands on the right occurrence; punctuation around the word stays outside.
        var raw = words[index];
        var start = raw.IndexOf(word, StringComparison.Ordinal);
        var before = string.Join(' ', words.Take(index)) + (index > 0 ? " " : "") + raw[..start];
        var after = raw[(start + word.Length)..] + (index < words.Length - 1 ? " " : "") + string.Join(' ', words.Skip(index + 1));
        return (before, after);
    }

    // A picture for a sentence: the longest word or phrase of the vocabulary it contains whose picture shows it.
    private static VocabularyWord? PictureIn(string text, Pictures pictures)
    {
        var padded = $" {Loose(text)} ";
        return pictures.ByTerm.Values
            .Where(w => w.IsExactPicture && w.Term.Length >= 3 && padded.Contains($" {Loose(w.Term)} "))
            .OrderByDescending(w => w.Term.Length)
            .FirstOrDefault();
    }

    /// <summary>"hello / hi" → ["hello", "hi"]; "Mexico — Mexican" → ["Mexico", "Mexican"]; "last name (surname UK)" → ["last name"].</summary>
    private static string[] Alternatives(string term)
    {
        var clean = ParenRegex().Replace(term, "").Trim();
        var parts = clean.Split([" / ", " — ", " - "], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? [term] : parts;
    }

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string TrimWord(string word) => word.Trim('.', ',', '!', '?', ';', ':', '"', '“', '”', '…', '(', ')', '¡', '¿', '«', '»');

    [GeneratedRegex(@"[.,!?;:""“”()¡¿«»—–\-]+")]
    private static partial Regex PunctuationRegex();

    [GeneratedRegex(@"\s*\([^)]*\)")]
    private static partial Regex ParenRegex();
}
