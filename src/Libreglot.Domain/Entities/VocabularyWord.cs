using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class VocabularyWord : Entity
{
    public VocabularyWord(string term, string translation, string topic, CefrLevel level, int? unit = null,
        string? image = null, string? description = null, bool exactPicture = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        Term = term;
        Translation = translation;
        Topic = topic;
        Level = level;
        Unit = unit;
        Image = string.IsNullOrWhiteSpace(image) ? null : image.Trim().ToLowerInvariant();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        IsExactPicture = Image is not null && exactPicture;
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

    /// <summary>
    /// The picture shows the word itself (an apple for "apple"), so it can be named from the picture alone. Otherwise it is
    /// only a hint (a ball of yarn for "hobby") and is shown next to the written word.
    /// </summary>
    public bool IsExactPicture { get; }
}
