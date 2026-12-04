using Libreglot.Domain.Enums;

namespace Libreglot.Application.Abstractions;

/// <param name="Id">Key of the forms in <see cref="VerbConjugation.Forms"/> ("present").</param>
/// <param name="Name">Name shown to the learner ("Presente").</param>
/// <param name="Level">Where the course teaches the tense, so it's only asked from there on.</param>
public sealed record VerbTense(string Id, string Name, CefrLevel Level, int? Unit = null);

/// <param name="Forms">Six forms per tense id, in the order of <see cref="VerbConjugationSet.Persons"/>, without the pronoun.
/// A form may list alternatives with '/' and optional letters in parentheses ("suis allé(e)").</param>
public sealed record VerbConjugation(string Verb, string Translation, CefrLevel Level, int? Unit,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Forms);

/// <param name="Persons">Six pronouns (singular, then plural); a slot may list alternatives with '/' ("il/elle").</param>
/// <param name="Elisions">Pronouns that shorten before a vowel or an h, e.g. "je" to "j'".</param>
public sealed record VerbConjugationSet(
    IReadOnlyList<string> Persons,
    IReadOnlyList<VerbTense> Tenses,
    IReadOnlyList<VerbConjugation> Verbs,
    IReadOnlyDictionary<string, string> Elisions)
{
    public static VerbConjugationSet Empty { get; } = new([], [], [], new Dictionary<string, string>());
}

public interface IVerbConjugationRepository
{
    Task<VerbConjugationSet> GetAsync(string courseId, CancellationToken ct = default);
}
