using System.Collections.Concurrent;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;

namespace Libreglot.Content.Grammar;

internal sealed record GrammarTokenDto(string Text, string? Lemma, string? Pos, string? Dep, int Head, string? Ipa);

internal sealed record GrammarGroupDto(string? Role, int Start, int End);

internal sealed record SentenceGrammarDto(string Text, List<GrammarTokenDto>? Tokens, List<GrammarGroupDto>? Groups);

/// <summary>Reads grammar.json once per course. Courses without the file simply have no annotations.</summary>
internal sealed class ContentGrammarRepository(ContentStore store) : IGrammarRepository
{
    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, SentenceGrammar>> _byCourse = new();

    public async Task<SentenceGrammar?> FindAsync(string courseId, string text, CancellationToken ct = default)
    {
        var sentences = await LoadAsync(courseId, ct);
        return sentences.GetValueOrDefault(SentenceGrammar.KeyOf(text));
    }

    private async Task<IReadOnlyDictionary<string, SentenceGrammar>> LoadAsync(string courseId, CancellationToken ct)
    {
        if (_byCourse.TryGetValue(courseId, out var cached)) return cached;

        var list = await store.ReadListAsync<SentenceGrammarDto>(courseId, "grammar.json", ct);
        var map = new Dictionary<string, SentenceGrammar>();
        foreach (var dto in list)
        {
            if (string.IsNullOrWhiteSpace(dto.Text)) continue;
            var tokens = (dto.Tokens ?? [])
                .Select(t => new GrammarToken(t.Text, t.Lemma ?? t.Text, t.Pos ?? "", t.Dep ?? "", t.Head,
                    string.IsNullOrWhiteSpace(t.Ipa) ? null : t.Ipa))
                .ToList();
            // A broken range would point outside the sentence: such a group is dropped, not shown.
            var groups = (dto.Groups ?? [])
                .Where(g => !string.IsNullOrWhiteSpace(g.Role) && g.Start >= 0 && g.Start < g.End && g.End <= tokens.Count)
                .Select(g => new GrammarGroup(g.Role!, g.Start, g.End))
                .ToList();
            map.TryAdd(SentenceGrammar.KeyOf(dto.Text), new SentenceGrammar(dto.Text, tokens, groups));
        }
        return _byCourse[courseId] = map;
    }
}
