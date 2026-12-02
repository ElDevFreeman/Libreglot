using Libreglot.Domain.Common;
using Libreglot.Domain.Enums;

namespace Libreglot.Domain.Entities;

public sealed class IrregularVerb : Entity
{
    public IrregularVerb(string baseForm, string pastSimple, string pastParticiple, string translation, CefrLevel level, int? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseForm);
        ArgumentException.ThrowIfNullOrWhiteSpace(pastSimple);
        ArgumentException.ThrowIfNullOrWhiteSpace(pastParticiple);

        BaseForm = baseForm;
        PastSimple = pastSimple;
        PastParticiple = pastParticiple;
        Translation = translation;
        Level = level;
        Unit = unit;
    }

    public string BaseForm { get; }

    /// <summary>May contain alternatives separated by '/', e.g. "was/were".</summary>
    public string PastSimple { get; }

    /// <summary>May contain alternatives separated by '/', e.g. "got/gotten".</summary>
    public string PastParticiple { get; }

    public string Translation { get; }
    public CefrLevel Level { get; }

    /// <summary>Course unit where the verb first appears (numbered per level), if any.</summary>
    public int? Unit { get; }

    public bool IsCorrectPastSimple(string answer) => MatchesAny(PastSimple, answer);

    public bool IsCorrectPastParticiple(string answer) => MatchesAny(PastParticiple, answer);

    private static bool MatchesAny(string accepted, string answer) =>
        accepted.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(form => string.Equals(form, answer?.Trim(), StringComparison.OrdinalIgnoreCase));
}
