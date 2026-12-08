using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Application.Dictation;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Dictation;

public class DictationSessionTests
{
    private static readonly DictationPhrase[] Phrases =
    [
        new("Where have you been all day?", "¿Dónde has estado todo el día?", "A worried roommate", CefrLevel.A1, "sofia", 1),
        new("I'm going home.", "Me voy a casa.", "Leaving work", CefrLevel.A1, unit: 2),
        new("We missed the train.", "Perdimos el tren.", "At the station", CefrLevel.A2, unit: 1)
    ];

    private static readonly SentenceExercise[] Sentences =
    [
        new("I am from Mexico.", "Soy de México.", CefrLevel.A1, 1),
        new("where have you been  all day?", "¿Dónde has estado?", CefrLevel.A1, 1),
        new("They went to the beach yesterday.", "Fueron a la playa ayer.", CefrLevel.A2, 1)
    ];

    private static DictationService Service(IGrammarRepository? grammar = null) =>
        new(new FakeDictation(Phrases), new FakeSentences(Sentences), grammar ?? new FakeGrammar(), TestCourses.Service(),
            new InOrder(), new DictationChecker());

    [Fact]
    public async Task Session_mixes_dictation_phrases_and_course_sentences_without_repeating_a_text()
    {
        var session = await Service().CreateSessionAsync(PracticeFilter.All, count: 10);

        Assert.Equal(
            ["Where have you been all day?", "I'm going home.", "We missed the train.", "I am from Mexico.", "They went to the beach yesterday."],
            session.Select(i => i.Phrase.Text));
        Assert.Equal([false, false, false, true, true], session.Select(i => i.FromSentences));
    }

    [Fact]
    public async Task Sentences_become_phrases_without_speaker_so_the_system_voice_reads_them()
    {
        var session = await Service().CreateSessionAsync(new PracticeFilter(CefrLevel.A1, 1));

        var sentence = Assert.Single(session, i => i.FromSentences);
        Assert.Null(sentence.Phrase.Speaker);
        Assert.Equal("Soy de México.", sentence.Phrase.Translation);
        Assert.Equal("", sentence.Phrase.Context);
        Assert.Equal(CefrLevel.A1, sentence.Phrase.Level);
        Assert.Equal(1, sentence.Phrase.Unit);
    }

    [Fact]
    public async Task Session_respects_the_level_and_unit_filter_for_both_sources()
    {
        var session = await Service().CreateSessionAsync(new PracticeFilter(CefrLevel.A1, 1));

        Assert.Equal(["Where have you been all day?", "I am from Mexico."], session.Select(i => i.Phrase.Text));
    }

    [Fact]
    public async Task Session_takes_at_most_count_items()
    {
        var session = await Service().CreateSessionAsync(PracticeFilter.All, count: 2);

        Assert.Equal(2, session.Count);
    }

    [Fact]
    public async Task Every_item_comes_with_its_initials_hint()
    {
        var session = await Service().CreateSessionAsync(PracticeFilter.All, count: 10);

        Assert.All(session, i => Assert.Equal(DictationService.BuildHint(i.Phrase), i.Hint));
        Assert.Equal("I'_ g____ h___.", session.Single(i => i.Phrase.Text == "I'm going home.").Hint);
    }

    [Fact]
    public void Initials_are_one_letter_per_word_and_each_word_gets_a_slot()
    {
        var phrase = new DictationPhrase("The brain is in the head.", "", "", CefrLevel.A1);

        Assert.Equal(["T", "b", "i", "i", "t", "h"], DictationService.Initials(phrase));
        Assert.Equal(["The", "brain", "is", "in", "the", "head."], DictationService.Words(phrase));
        Assert.Equal(["I", "9", "a"], DictationService.Initials(new DictationPhrase("'It's 9 a.m.'", "", "", CefrLevel.A1)));
    }

    [Theory]
    [InlineData("brain", "", "b")]
    [InlineData("brain", "br", "bra")]
    [InlineData("brain", "BRx", "bra")]
    [InlineData("don’t", "don'", "don’t")]
    [InlineData("head.", "head", "head.")]
    [InlineData("head.", "head.", "head.")]
    public void Hint_reveals_the_next_letter_of_the_word(string word, string typed, string revealed)
    {
        Assert.Equal(revealed, DictationService.RevealNextLetter(word, typed));
    }

    [Fact]
    public async Task Grammar_breakdown_groups_the_sentence_parts_with_ipa_and_spanish_labels()
    {
        var grammar = new FakeGrammar(new SentenceGrammar("I am from Mexico.",
        [
            new("I", "I", "PRON", "nsubj", 1, "aɪ"),
            new("am", "be", "AUX", "ROOT", 1, "æm"),
            new("from", "from", "ADP", "prep", 1, "frʌm"),
            new("Mexico", "Mexico", "PROPN", "pobj", 2, "mɛksɪkoʊ"),
            new(".", ".", "PUNCT", "punct", 1)
        ], [new("subject", 0, 1), new("verb", 1, 2), new("prepositional", 2, 4)]));

        var parts = await Service(grammar).GetGrammarAsync(Sentences[0].Sentence);

        Assert.Equal(["Sujeto", "Verbo", "Frase preposicional"], parts.Select(p => p.Label));
        Assert.Equal([new GrammarWord("I", "aɪ", "Pronombre", "Sujeto")], parts[0].Words);
        Assert.Equal([new GrammarWord("am", "æm", "Verbo auxiliar", "Verbo principal")], parts[1].Words);
        Assert.Equal(
        [
            new GrammarWord("from", "frʌm", "Preposición", "Preposición"),
            new GrammarWord("Mexico", "mɛksɪkoʊ", "Nombre propio", "Complemento de la preposición")
        ], parts[2].Words);
    }

    [Fact]
    public async Task Words_outside_any_group_form_unlabelled_parts_and_unknown_ipa_stays_empty()
    {
        var grammar = new FakeGrammar(new SentenceGrammar("Yes, I can.",
        [
            new("Yes", "yes", "INTJ", "intj", 3),
            new(",", ",", "PUNCT", "punct", 3),
            new("I", "I", "PRON", "nsubj", 3, "aɪ"),
            new("can", "can", "AUX", "ROOT", 3, "kæn"),
            new(".", ".", "PUNCT", "punct", 3)
        ], [new("subject", 2, 3), new("verb", 3, 4)]));

        var parts = await Service(grammar).GetGrammarAsync("Yes, I can.");

        Assert.Equal([null, "Sujeto", "Verbo"], parts.Select(p => p.Label));
        Assert.Equal([new GrammarWord("Yes", null, "Interjección", null)], parts[0].Words);
    }

    [Fact]
    public async Task Annotation_without_groups_is_one_unlabelled_part()
    {
        var grammar = new FakeGrammar(new SentenceGrammar("Hello there.",
            [new("Hello", "hello", "INTJ", "ROOT", 0), new("there", "there", "ADV", "advmod", 0), new(".", ".", "PUNCT", "punct", 0)]));

        var part = Assert.Single(await Service(grammar).GetGrammarAsync("Hello there."));

        Assert.Null(part.Label);
        Assert.Equal(["Hello", "there"], part.Words.Select(w => w.Text));
    }

    [Fact]
    public async Task Sentence_without_annotation_has_no_breakdown()
    {
        Assert.Empty(await Service().GetGrammarAsync("Nobody annotated this."));
    }

    [Fact]
    public void Check_still_compares_word_by_word()
    {
        var result = Service().Check(Phrases[0], "where have you been all day?");

        Assert.True(result.IsPerfect);
        Assert.False(Service().Check(Phrases[0], "Where you been all day?").IsPerfect);
    }

    [Fact]
    public void Typed_slots_are_checked_with_optional_punctuation()
    {
        var phrase = new DictationPhrase("Yes, I like eggs, but I don’t like tea!", "", "", CefrLevel.A1);

        Assert.True(Service().CheckSlots(phrase, ["yes", "I", "like", "eggs", "but", "I", "don't", "like", "tea"]).IsPerfect);
        var result = Service().CheckSlots(phrase, ["yes", "I", "like", "eggs", "but", "I", "dont", "", "tea"]);
        Assert.Equal(WordStatus.Misspelled, result.Words.Single(w => w.Expected == "don’t").Status);
        Assert.Equal(WordStatus.Missing, result.Words[7].Status);
    }

    private sealed class FakeDictation(IReadOnlyList<DictationPhrase> phrases) : IDictationRepository
    {
        public Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DictationPhrase>>(phrases.Where(p => level is null || p.Level == level).ToList());
    }

    private sealed class FakeSentences(IReadOnlyList<SentenceExercise> sentences) : ISentenceRepository
    {
        public Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(string courseId, CefrLevel? level, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SentenceExercise>>(sentences.Where(s => level is null || s.Level == level).ToList());
    }

    private sealed class FakeGrammar(params SentenceGrammar[] sentences) : IGrammarRepository
    {
        public Task<SentenceGrammar?> FindAsync(string courseId, string text, CancellationToken ct = default) =>
            Task.FromResult(sentences.FirstOrDefault(s => SentenceGrammar.KeyOf(s.Text) == SentenceGrammar.KeyOf(text)));
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }
}
