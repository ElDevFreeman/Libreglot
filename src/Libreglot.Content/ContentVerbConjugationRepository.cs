using Libreglot.Application.Abstractions;
using Libreglot.Domain.Enums;

namespace Libreglot.Content;

// Shape of Courses/{courseId}/verb-conjugations.json.
internal sealed record VerbConjugationsDto(List<string> Persons, List<VerbTenseDto> Tenses, List<ConjugatedVerbDto> Verbs,
    Dictionary<string, string>? Elisions = null);

internal sealed record VerbTenseDto(string Id, string Name, CefrLevel Level, int? Unit = null);

internal sealed record ConjugatedVerbDto(string Verb, string? Translation, CefrLevel Level, Dictionary<string, List<string>> Tenses, int? Unit = null);

internal sealed class ContentVerbConjugationRepository(ContentStore store) : IVerbConjugationRepository
{
    public async Task<VerbConjugationSet> GetAsync(string courseId, CancellationToken ct = default)
    {
        var dto = await store.ReadAsync<VerbConjugationsDto>(courseId, "verb-conjugations.json", ct);
        if (dto is null) return VerbConjugationSet.Empty;

        return new VerbConjugationSet(
            dto.Persons,
            dto.Tenses.Select(t => new VerbTense(t.Id, t.Name, t.Level, t.Unit)).ToList(),
            dto.Verbs.Select(v => new VerbConjugation(v.Verb, v.Translation ?? "", v.Level, v.Unit,
                v.Tenses.ToDictionary(t => t.Key, t => (IReadOnlyList<string>)t.Value))).ToList(),
            dto.Elisions ?? []);
    }
}
