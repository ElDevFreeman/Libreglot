using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class VocabularyWord : Entity
{
    public VocabularyWord(string term, string translation, string topic, CefrLevel level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        Term = term;
        Translation = translation;
        Topic = topic;
        Level = level;
    }

    public string Term { get; }
    public string Translation { get; }
    public string Topic { get; }
    public CefrLevel Level { get; }
}
