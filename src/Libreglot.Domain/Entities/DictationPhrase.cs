using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

/// <summary>A sentence the learner hears and must transcribe.</summary>
public sealed class DictationPhrase : Entity
{
    public DictationPhrase(string text, string translation, string context, CefrLevel level, string? speaker = null, int? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        Text = text;
        Translation = translation;
        Context = context;
        Level = level;
        Speaker = string.IsNullOrWhiteSpace(speaker) ? null : speaker.Trim().ToLowerInvariant();
        Unit = unit;
    }

    public string Text { get; }
    public string Translation { get; }

    /// <summary>Scene description, e.g. "Two friends at a coffee shop".</summary>
    public string Context { get; }

    public CefrLevel Level { get; }

    /// <summary>Id of the character who says the phrase (e.g. "sofia"), or null for an unnamed voice.</summary>
    public string? Speaker { get; }

    /// <summary>Course unit the phrase belongs to, if any.</summary>
    public int? Unit { get; }
}
