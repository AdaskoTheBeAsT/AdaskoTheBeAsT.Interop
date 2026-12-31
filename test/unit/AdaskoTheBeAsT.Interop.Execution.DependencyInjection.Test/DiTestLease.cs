namespace AdaskoTheBeAsT.Interop.Execution.DependencyInjection.Test;

internal sealed class DiTestLease(int slot, Action<int>? onDispose = null) : IDisposable
{
    private int _disposed;

    public int Slot { get; } = slot;

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            onDispose?.Invoke(Slot);
        }
    }
}
