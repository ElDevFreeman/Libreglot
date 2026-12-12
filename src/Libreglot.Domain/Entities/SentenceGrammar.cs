namespace Libreglot.Domain.Entities;

/// <summary>
/// One word (or punctuation mark) of an annotated sentence, as spaCy tags it (tools/annotate-grammar):
/// Universal POS tag (<c>NOUN</c>, <c>VERB</c>, <c>PUNCT</c>…) and dependency label (<c>nsubj</c>, <c>ROOT</c>, <c>dobj</c>…).
/// </summary>
/// <param name="Head">Index of the token this one depends on (itself for the root).</param>
/// <param name="Ipa">IPA pronunciation (CMU Pronouncing Dictionary), or <c>null</c> when the word is unknown.</param>
public sealed record GrammarToken(string Text, string Lemma, string Pos, string Dep, int Head, string? Ipa = null);

/// <summary>
/// A part of the sentence (<c>subject</c>, <c>verb</c>, <c>object</c>, <c>indirect_object</c>, <c>prepositional</c>,
/// <c>complement</c>, <c>adverbial</c>) covering the tokens [<paramref name="Start"/>, <paramref name="End"/>).
/// </summary>
public sealed record GrammarGroup(string Role, int Start, int End);

/// <summary>A course sentence split into its tokens, with the part of speech and role of each one, and its parts.</summary>
public sealed record SentenceGrammar(string Text, IReadOnlyList<GrammarToken> Tokens, IReadOnlyList<GrammarGroup>? Groups = null)
{
    /// <summary>Parts of the sentence in order, never overlapping; empty when the sentence has none.</summary>
    public IReadOnlyList<GrammarGroup> Groups { get; } = Groups ?? [];

    /// <summary>
    /// Key used to match a sentence with its annotation: spaces collapsed, curly quotes made straight, lower case.
    /// So a small edit of spacing or apostrophe style doesn't lose the annotation.
    /// </summary>
    public static string KeyOf(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Replace('\u2018', '\'').Replace('\u2019', '\'').Replace('\u02BC', '\'')
            .Replace('\u201C', '"').Replace('\u201D', '"')
            .ToLowerInvariant();
}
