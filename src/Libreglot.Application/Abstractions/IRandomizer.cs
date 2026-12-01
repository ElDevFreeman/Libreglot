namespace Libreglot.Application.Abstractions;

/// <summary>Abstraction over randomness so game logic can be tested deterministically.</summary>
public interface IRandomizer
{
    int Next(int maxExclusive);

    IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source);
}
