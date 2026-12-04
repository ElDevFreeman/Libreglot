using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;

namespace Libreglot.Application.Games;

/// <param name="Pronoun">The pronoun as shown before the answer, already elided ("j'").</param>
/// <param name="Form">The expected form as the course writes it, without the pronoun ("suis allé(e)").</param>
public sealed record VerbQuestion(VerbConjugation Verb, VerbTense Tense, string Pronoun, string Form)
{
    public string Answer => Pronoun.EndsWith('\'') ? Pronoun + Form : $"{Pronoun} {Form}";
}

public enum VerbAnswer
{
    Correct,
    /// <summary>Right letters, wrong or missing accents: still a mistake.</summary>
    AccentsOnly,
    Wrong
}

public sealed partial class VerbBattleGame(IVerbConjugationRepository repository, CourseService courses, IRandomizer randomizer)
{
    /// <summary>Verbs and tenses learned up to the filter, each question with a random person.</summary>
    public async Task<IReadOnlyList<VerbQuestion>> CreateRoundAsync(PracticeFilter upTo, int count = 15, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var set = await repository.GetAsync(course.Id, ct);

        var tenses = set.Tenses.Where(t => upTo.IncludesUpTo(t.Level, t.Unit)).ToList();
        if (tenses.Count == 0 && set.Tenses.Count > 0) tenses = [set.Tenses[0]];
        var verbs = randomizer.Shuffle(set.Verbs.Where(v => upTo.IncludesUpTo(v.Level, v.Unit)));
        if (verbs.Count == 0 || tenses.Count == 0 || set.Persons.Count == 0) return [];

        var questions = new List<VerbQuestion>();
        for (var i = 0; i < count; i++)
        {
            var verb = verbs[i % verbs.Count];
            var available = tenses.Where(t => verb.Forms.TryGetValue(t.Id, out var f) && f.Count == set.Persons.Count).ToList();
            if (available.Count == 0) continue;

            var tense = available[randomizer.Next(available.Count)];
            var person = randomizer.Next(set.Persons.Count);
            var options = set.Persons[person].Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var pronoun = options[randomizer.Next(options.Length)];
            var form = verb.Forms[tense.Id][person];

            if (set.Elisions.TryGetValue(pronoun, out var elided) && StartsWithVowelSound(form)) pronoun = elided;
            questions.Add(new VerbQuestion(verb, tense, pronoun, form));
        }
        return questions;
    }

    /// <summary>Case and extra spaces don't matter, accents do. The pronoun may be typed too.</summary>
    public static VerbAnswer Check(VerbQuestion question, string answer)
    {
        var typed = Normalize(answer);
        var pronoun = Normalize(question.Pronoun);
        if (pronoun.EndsWith('\'') ? typed.StartsWith(pronoun) : typed.StartsWith(pronoun + " "))
            typed = typed[pronoun.Length..].TrimStart();

        var accepted = Accepted(question.Form).Select(Normalize).ToList();
        if (accepted.Contains(typed)) return VerbAnswer.Correct;
        return typed.Length > 0 && accepted.Any(a => Fold(a) == Fold(typed)) ? VerbAnswer.AccentsOnly : VerbAnswer.Wrong;
    }

    /// <summary>"suis allé(e)"  "suis allé", "suis allée"; "a/b"  "a", "b".</summary>
    public static IEnumerable<string> Accepted(string form) =>
        form.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).SelectMany(Expand);

    private static IEnumerable<string> Expand(string form)
    {
        var m = OptionalRegex().Match(form);
        if (!m.Success) return [form];
        var rest = form[(m.Index + m.Length)..];
        var before = form[..m.Index];
        return Expand(rest).SelectMany(r => new[] { before + r, before + m.Groups[1].Value + r });
    }

    private static bool StartsWithVowelSound(string form) =>
        form.Length > 0 && "aeiouhâàéèêëîïôûüœ".Contains(char.ToLowerInvariant(form[0]));

    private static string Normalize(string? text) =>
        SpacesRegex().Replace((text ?? "").Replace('’', '\'').Trim().ToLowerInvariant(), " ").Replace("' ", "'");

    private static string Fold(string text) =>
        new(text.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());

    [GeneratedRegex(@"\(([^)]*)\)")]
    private static partial Regex OptionalRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
