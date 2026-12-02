using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class VocabularyWord : Entity
{
    public VocabularyWord(string term, string translation, string topic, CefrLevel level, int? unit = null,
        string? image = null, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        Term = term;
        Translation = translation;
        Topic = topic;
        Level = level;
        Unit = unit;
        Image = string.IsNullOrWhiteSpace(image) ? null : image.Trim().ToLowerInvariant();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public string Term { get; }
    public string Translation { get; }
    public string Topic { get; }
    public CefrLevel Level { get; }

    /// <summary>Course unit it belongs to (numbered per level), if any.</summary>
    public int? Unit { get; }

    /// <summary>
    /// Picture of the word, a path without extension in wwwroot/img/words: an OpenMoji hexcode ("1f34e") or a
    /// Mulberry Symbols pictogram ("mulberry/hire").
    /// </summary>
    public string? Image { get; }

    /// <summary>Short clue in the target language, shown with the picture ("A round fruit, red or green.").</summary>
    public string? Description { get; }

    public bool HasPicture => Image is not null;
}
