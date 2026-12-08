using Libreglot.Domain.Entities;
using Libreglot.Content;
using Libreglot.Content.Grammar;
using Libreglot.Infrastructure.Content;

namespace Libreglot.Application.Tests.Content;

public class GrammarFileTests
{
    private static readonly ContentStore Store = new(new EmbeddedContentSource());

    [Fact]
    public async Task Annotation_is_found_by_normalized_sentence_text()
    {
        var repository = new ContentGrammarRepository(new ContentStore(new FakeSource(
            """[{"text":"I'm from Mexico.","tokens":[{"text":"I","lemma":"I","pos":"PRON","dep":"nsubj","head":1,"ipa":"aɪ"},{"text":"'m","lemma":"be","pos":"AUX","dep":"ROOT","head":1}],"groups":[{"role":"subject","start":0,"end":1}]}]""")));

        var grammar = await repository.FindAsync("en-es", "  i\u2019m   FROM Mexico. ");

        Assert.NotNull(grammar);
        Assert.Equal("I'm from Mexico.", grammar.Text);
        Assert.Equal(["PRON", "AUX"], grammar.Tokens.Select(t => t.Pos));
        Assert.Equal(1, grammar.Tokens[0].Head);
        Assert.Equal("aɪ", grammar.Tokens[0].Ipa);
        Assert.Null(grammar.Tokens[1].Ipa);
        Assert.Equal([new GrammarGroup("subject", 0, 1)], grammar.Groups);
        Assert.Null(await repository.FindAsync("en-es", "Not annotated."));
    }

    [Fact]
    public async Task Course_without_grammar_file_has_no_annotations()
    {
        var repository = new ContentGrammarRepository(new ContentStore(new FakeSource(null)));

        Assert.Null(await repository.FindAsync("fr-es", "Bonjour !"));
    }

    [Fact]
    public async Task French_course_has_no_grammar_file_and_reads_as_empty()
    {
        Assert.Null(await new ContentGrammarRepository(Store).FindAsync("fr-es", "Bonjour !"));
    }

    [Fact]
    public async Task English_course_annotates_every_dictation_phrase_and_sentence()
    {
        var repository = new ContentGrammarRepository(Store);
        var phrases = await new ContentDictationRepository(Store).GetByLevelAsync("en-es", null);
        var sentences = await new ContentSentenceRepository(Store).GetByLevelAsync("en-es", null);

        var missing = phrases.Select(p => p.Text).Concat(sentences.Select(s => s.Sentence))
            .Where(t => repository.FindAsync("en-es", t).Result is null)
            .ToList();

        Assert.True(missing.Count == 0, "Run tools/annotate-grammar. Missing: " + string.Join(" | ", missing.Take(5)));
        var grammar = (await repository.FindAsync("en-es", "I am from Mexico."))!;
        Assert.Equal(["I", "am", "from", "Mexico", "."], grammar.Tokens.Select(t => t.Text));
        Assert.Equal("PUNCT", grammar.Tokens[^1].Pos);
        Assert.Equal(["aɪ", "æm", "frʌm"], grammar.Tokens.Take(3).Select(t => t.Ipa));
        Assert.Equal([new GrammarGroup("subject", 0, 1), new GrammarGroup("verb", 1, 2), new GrammarGroup("prepositional", 2, 4)], grammar.Groups);
    }

    private sealed class FakeSource(string? grammarJson) : IContentSource
    {
        public Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(["en-es"]);

        public Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default) =>
            Task.FromResult(file == "grammar.json" ? grammarJson : null);
    }
}
