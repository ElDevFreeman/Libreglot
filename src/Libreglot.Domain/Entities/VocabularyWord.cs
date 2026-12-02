using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class VocabularyWord : Entity
{
    public VocabularyWord(string term, string translation, string topic, CefrLevel level, int? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        Term = term;
        Translation = translation;
        Topic = topic;
        Level = level;
        Unit = unit;
    }

    public string Term { get; }
    public string Translation { get; }
    public string Topic { get; }
    public CefrLevel Level { get; }

    /// <summary>Course unit it belongs to (numbered per level), if any.</summary>
    public int? Unit { get; }
}
