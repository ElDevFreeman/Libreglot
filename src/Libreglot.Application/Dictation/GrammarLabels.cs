namespace Libreglot.Application.Dictation;

/// <summary>
/// Spanish names for the spaCy tags of grammar.json (tools/annotate-grammar): the part of speech (Universal POS)
/// and the role in the sentence (dependency label, English model).
/// </summary>
public static class GrammarLabels
{
    private static readonly HashSet<string> Articles = new(["a", "an", "the"], StringComparer.OrdinalIgnoreCase);

    public static bool IsPunctuation(string pos) => pos is "PUNCT" or "SPACE";

    /// <param name="word">The word itself: determiners that are articles (a, an, the) are called "Artículo".</param>
    public static string PartOfSpeech(string pos, string word) => pos switch
    {
        "NOUN" => "Sustantivo",
        "PROPN" => "Nombre propio",
        "VERB" => "Verbo",
        "AUX" => "Verbo auxiliar",
        "PRON" => "Pronombre",
        "DET" => Articles.Contains(word) ? "Artículo" : "Determinante",
        "ADJ" => "Adjetivo",
        "ADV" => "Adverbio",
        "ADP" => "Preposición",
        "CCONJ" or "SCONJ" => "Conjunción",
        "PART" => "Partícula",
        "NUM" => "Número",
        "INTJ" => "Interjección",
        _ => "Otro"
    };

    /// <summary>Name of a part of the sentence (grammar.json "groups"), or <c>null</c> for an unknown one.</summary>
    public static string? Group(string role) => role switch
    {
        "subject" => "Sujeto",
        "verb" => "Verbo",
        "object" => "Objeto directo",
        "indirect_object" => "Objeto indirecto",
        "prepositional" => "Frase preposicional",
        "complement" => "Complemento",
        "adverbial" => "Complemento circunstancial",
        _ => null
    };

    /// <summary>Role of the word in the sentence, or <c>null</c> when the label has no simple name for a learner.</summary>
    public static string? Role(string dep) => dep switch
    {
        "nsubj" or "nsubjpass" => "Sujeto",
        "ROOT" => "Verbo principal",
        "dobj" => "Objeto directo",
        "iobj" or "dative" => "Objeto indirecto",
        "pobj" => "Complemento de la preposición",
        "attr" or "acomp" => "Atributo",
        "aux" or "auxpass" => "Auxiliar",
        "neg" => "Negación",
        "amod" => "Modificador",
        "advmod" => "Modificador del verbo",
        "prep" => "Preposición",
        "det" => "Determinante",
        "poss" => "Posesivo",
        "compound" => "Parte de un compuesto",
        "prt" => "Partícula del verbo",
        "xcomp" or "ccomp" => "Complemento",
        _ => null
    };
}
