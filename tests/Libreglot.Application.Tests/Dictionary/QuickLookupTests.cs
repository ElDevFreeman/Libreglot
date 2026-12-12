using Libreglot.Application.Abstractions;
using Libreglot.Application.Words;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Words;

public class QuickLookupTests
{
    private static readonly VocabularyWord Pay = new("pay", "pagar", "Money", CefrLevel.A1);
    private static readonly VocabularyWord PayNoun = new("pay", "paga", "Money", CefrLevel.A2);
    private static readonly VocabularyWord Payday = new("payday", "día de pago", "Money", CefrLevel.A2);
    private static readonly VocabularyWord Cafe = new("café", "cafetería", "Places", CefrLevel.A1);

    private static SentenceExercise Sentence(string text) => new(text, "traducción", CefrLevel.A1);

    private static DictionaryEntry Entry(VocabularyWord word, params SentenceExercise[] examples) => new(word, examples);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_query_has_no_items(string query)
    {
        var result = new DictionaryResult([Entry(Pay)], []);

        Assert.Empty(QuickLookup.Items(result, query, includeOnline: true));
    }

    [Fact]
    public void Course_words_keep_their_rank_and_merge_translations_of_the_same_term()
    {
        var example = Sentence("I pay the rent.");
        var result = new DictionaryResult([Entry(Pay, example), Entry(PayNoun), Entry(Payday)], []);

        var items = QuickLookup.Items(result, "pay", includeOnline: true);

        Assert.Equal(["pay", "payday"], items.Select(i => i.Term));
        Assert.Equal("pagar, paga", items[0].Translation);
        Assert.All(items, i => Assert.Equal(QuickLookupSource.Course, i.Source));
        Assert.Same(Pay, items[0].Word);
        Assert.Equal([example], items[0].Examples);
    }

    [Fact]
    public void Query_that_is_not_a_course_word_is_offered_online_after_the_course_words()
    {
        var sentence = Sentence("Put your savings in the bank.");
        var result = new DictionaryResult([Entry(Payday)], [sentence]);

        var items = QuickLookup.Items(result, "  pay  ", includeOnline: true);

        Assert.Equal(["payday", "pay"], items.Select(i => i.Term));
        var online = items[^1];
        Assert.Equal(QuickLookupSource.Online, online.Source);
        Assert.Null(online.Translation);
        Assert.Null(online.Word);
        Assert.Equal([sentence], online.Examples);
    }

    [Fact]
    public void Query_matching_a_course_word_ignoring_case_and_accents_is_not_offered_online()
    {
        var result = new DictionaryResult([Entry(Cafe)], []);

        var items = QuickLookup.Items(result, "CAFE", includeOnline: true);

        Assert.Equal(["café"], items.Select(i => i.Term));
    }

    [Fact]
    public void Query_that_is_a_course_translation_is_not_offered_online()
    {
        var result = new DictionaryResult([Entry(Payday)], []);

        var items = QuickLookup.Items(result, "Día de pago", includeOnline: true);

        Assert.Equal(["payday"], items.Select(i => i.Term));
    }

    [Fact]
    public void Without_online_only_course_words_are_listed()
    {
        var result = new DictionaryResult([], [Sentence("Savings matter.")]);

        Assert.Empty(QuickLookup.Items(result, "savings", includeOnline: false));
    }

    [Fact]
    public void The_online_item_stays_when_the_list_is_full()
    {
        var words = Enumerable.Range(1, 10)
            .Select(i => Entry(new VocabularyWord($"pay{i}", $"pago {i}", "Money", CefrLevel.A1)))
            .ToList();

        var items = QuickLookup.Items(new DictionaryResult(words, []), "pay", includeOnline: true, max: 4);

        Assert.Equal(["pay1", "pay2", "pay3", "pay"], items.Select(i => i.Term));
    }

    [Theory]
    [InlineData(-1, 1, 3, 0)]
    [InlineData(0, 1, 3, 1)]
    [InlineData(2, 1, 3, 0)]
    [InlineData(-1, -1, 3, 2)]
    [InlineData(0, -1, 3, 2)]
    [InlineData(0, 1, 0, -1)]
    public void Move_wraps_around_the_list(int index, int delta, int count, int expected)
    {
        Assert.Equal(expected, QuickLookup.Move(index, delta, count));
    }

    [Fact]
    public void Preview_takes_phonetic_part_of_speech_and_first_definition_of_the_matching_entry()
    {
        var lookup = OnlineDictionaryLookup.Found([
            new OnlineDictionaryEntry("payday loan", "/x/", null, [new OnlineMeaning("noun", [new OnlineDefinition("A loan.", null)], [])]),
            new OnlineDictionaryEntry("Payday", null, null, [
                new OnlineMeaning("verb", [], []),
                new OnlineMeaning("noun", [new OnlineDefinition("The day you get paid.", null), new OnlineDefinition("Other.", null)], [])
            ]),
            new OnlineDictionaryEntry("payday", "/ˈpeɪ.deɪ/", null, [])
        ]);

        var preview = QuickLookup.Preview(lookup, "payday");

        Assert.Equal(new OnlinePreview("/ˈpeɪ.deɪ/", "sustantivo", "The day you get paid."), preview);
    }

    [Fact]
    public void Preview_is_null_unless_found()
    {
        Assert.Null(QuickLookup.Preview(OnlineDictionaryLookup.Unavailable, "pay"));
        Assert.Null(QuickLookup.Preview(OnlineDictionaryLookup.NotFound, "pay"));
        Assert.Null(QuickLookup.Preview(null, "pay"));
    }

    [Theory]
    [InlineData("noun", "sustantivo")]
    [InlineData(" Verb ", "verbo")]
    [InlineData("abbreviation", "abbreviation")]
    public void Part_of_speech_is_named_in_spanish(string value, string expected)
    {
        Assert.Equal(expected, QuickLookup.PartOfSpeech(value));
    }

    [Theory]
    [InlineData("Friday is payday.", "payday", "Friday is ", "payday", ".")]
    [InlineData("PAYDAY is Friday.", "payday", "", "PAYDAY", " is Friday.")]
    [InlineData("Paydays are fun, payday too.", "payday", "Paydays are fun, ", "payday", " too.")]
    [InlineData("No match here.", "payday", "No match here.", "", "")]
    public void Highlight_splits_the_sentence_around_the_whole_word(string sentence, string term, string before, string match, string after)
    {
        Assert.Equal((before, match, after), QuickLookup.Highlight(sentence, term));
    }
}
