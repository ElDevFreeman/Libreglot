using Libreglot.Application.Abstractions;

namespace Libreglot.Infrastructure.Services;

internal sealed class DefaultRandomizer : IRandomizer
{
    public int Next(int maxExclusive) => Random.Shared.Next(maxExclusive);

    public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source)
    {
        var items = source.ToArray();
        Random.Shared.Shuffle(items);
        return items;
    }
}
