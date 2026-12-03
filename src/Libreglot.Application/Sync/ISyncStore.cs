namespace Libreglot.Application.Sync;

/// <summary>The device's copy of the learner's progress, as the sync needs it.</summary>
public interface ISyncStore
{
    /// <summary>Account the device is linked to, or null.</summary>
    Task<string?> GetAccountAsync(CancellationToken ct = default);

    /// <summary>Links the device to an account; everything on it is sent there on the next sync.</summary>
    Task BindAsync(string accountId, CancellationToken ct = default);

    /// <summary>Unlinks the device. The progress stays on it.</summary>
    Task UnbindAsync(CancellationToken ct = default);

    /// <summary>Exchanges changes with the server; returns whether anything arrived from it.</summary>
    Task<bool> SyncAsync(Func<SyncRequest, CancellationToken, Task<SyncResponse>> send, CancellationToken ct = default);
}

/// <summary>Raised when the learner's progress changed on this device and has to reach the server.</summary>
public sealed class LocalChanges
{
    public event Action? Saved;

    public void Notify() => Saved?.Invoke();
}
