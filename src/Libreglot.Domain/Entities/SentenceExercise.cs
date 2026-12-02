using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

/// <summary>A sentence the learner rebuilds by putting shuffled words in order.</summary>
public sealed class SentenceExercise : Entity
{
    public SentenceExercise(string sentence, string translation, CefrLevel level, int? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sentence);

        Sentence = sentence;
        Translation = translation;
        Level = level;
        Unit = unit;
    }

    public string Sentence { get; }
    public string Translation { get; }
    public CefrLevel Level { get; }

    /// <summary>Course unit it belongs to (numbered per level), if any.</summary>
    public int? Unit { get; }

    public IReadOnlyList<string> Words =>
        Sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
