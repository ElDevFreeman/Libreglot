using Libreglot.Application.Dictation;

namespace Libreglot.Application.Tests.Dictation;

public class GrammarLabelsTests
{
    [Theory]
    [InlineData("NOUN", "coffee", "Sustantivo")]
    [InlineData("PROPN", "Mexico", "Nombre propio")]
    [InlineData("VERB", "like", "Verbo")]
    [InlineData("AUX", "does", "Verbo auxiliar")]
    [InlineData("PRON", "she", "Pronombre")]
    [InlineData("DET", "this", "Determinante")]
    [InlineData("DET", "my", "Determinante")]
    [InlineData("DET", "a", "Artículo")]
    [InlineData("DET", "An", "Artículo")]
    [InlineData("DET", "the", "Artículo")]
    [InlineData("ADJ", "large", "Adjetivo")]
    [InlineData("ADV", "again", "Adverbio")]
    [InlineData("ADP", "from", "Preposición")]
    [InlineData("CCONJ", "and", "Conjunción")]
    [InlineData("SCONJ", "because", "Conjunción")]
    [InlineData("PART", "to", "Partícula")]
    [InlineData("NUM", "two", "Número")]
    [InlineData("INTJ", "please", "Interjección")]
    public void Part_of_speech_is_labelled_in_spanish(string pos, string word, string label)
    {
        Assert.Equal(label, GrammarLabels.PartOfSpeech(pos, word));
    }

    [Theory]
    [InlineData("X")]
    [InlineData("SYM")]
    [InlineData("")]
    public void Unknown_part_of_speech_is_labelled_other(string pos)
    {
        Assert.Equal("Otro", GrammarLabels.PartOfSpeech(pos, "x"));
    }

    [Theory]
    [InlineData("nsubj", "Sujeto")]
    [InlineData("nsubjpass", "Sujeto")]
    [InlineData("ROOT", "Verbo principal")]
    [InlineData("dobj", "Objeto directo")]
    [InlineData("iobj", "Objeto indirecto")]
    [InlineData("dative", "Objeto indirecto")]
    [InlineData("pobj", "Complemento de la preposición")]
    [InlineData("attr", "Atributo")]
    [InlineData("acomp", "Atributo")]
    [InlineData("aux", "Auxiliar")]
    [InlineData("auxpass", "Auxiliar")]
    [InlineData("neg", "Negación")]
    [InlineData("amod", "Modificador")]
    [InlineData("advmod", "Modificador del verbo")]
    [InlineData("prep", "Preposición")]
    [InlineData("det", "Determinante")]
    [InlineData("poss", "Posesivo")]
    [InlineData("compound", "Parte de un compuesto")]
    [InlineData("prt", "Partícula del verbo")]
    [InlineData("xcomp", "Complemento")]
    [InlineData("ccomp", "Complemento")]
    public void Role_is_labelled_in_spanish(string dep, string label)
    {
        Assert.Equal(label, GrammarLabels.Role(dep));
    }

    [Theory]
    [InlineData("punct")]
    [InlineData("cc")]
    [InlineData("conj")]
    [InlineData("")]
    public void Other_dependencies_have_no_role(string dep)
    {
        Assert.Null(GrammarLabels.Role(dep));
    }

    [Theory]
    [InlineData("subject", "Sujeto")]
    [InlineData("verb", "Verbo")]
    [InlineData("object", "Objeto directo")]
    [InlineData("indirect_object", "Objeto indirecto")]
    [InlineData("prepositional", "Frase preposicional")]
    [InlineData("complement", "Complemento")]
    [InlineData("adverbial", "Complemento circunstancial")]
    public void Sentence_parts_are_labelled_in_spanish(string role, string label)
    {
        Assert.Equal(label, GrammarLabels.Group(role));
    }

    [Fact]
    public void Unknown_sentence_part_has_no_label()
    {
        Assert.Null(GrammarLabels.Group("whatever"));
    }

    [Fact]
    public void Punctuation_is_skipped()
    {
        Assert.True(GrammarLabels.IsPunctuation("PUNCT"));
        Assert.False(GrammarLabels.IsPunctuation("NOUN"));
    }
}
