using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Tests.Games;

internal sealed class TypingGameVocabulary(params VocabularyWord[] words) : IVocabularyRepository
{
    public Task<IReadOnlyList<VocabularyWord>> GetAllAsync(string courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VocabularyWord>>(words);
}

internal sealed class TypingGameRandomizer : IRandomizer
{
    public int Next(int maxExclusive) => 0;

    public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
}
