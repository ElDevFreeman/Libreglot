using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

/// <summary>A sentence the learner hears and must transcribe.</summary>
public sealed class DictationPhrase : Entity
{
    public DictationPhrase(string text, string translation, string context, CefrLevel level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        Text = text;
        Translation = translation;
        Context = context;
        Level = level;
    }

    public string Text { get; }
    public string Translation { get; }

    /// <summary>Scene description, e.g. "Two friends at a coffee shop".</summary>
    public string Context { get; }

    public CefrLevel Level { get; }
}
