using Libreglot.Application.Abstractions;

namespace Libreglot.Infrastructure.Services;

/// <summary>On a device there is one learner: everything belongs to the same (empty) owner.</summary>
internal sealed class LocalUserContext : IUserContext
{
    public ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default) => ValueTask.FromResult("");
}
