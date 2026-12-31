namespace AdaskoTheBeAsT.Interop.Execution.DependencyInjection.Test;

internal sealed class DiTestLease : IDisposable
{
    private readonly Action<int>? _onDispose;
    private int _disposed;

    public DiTestLease(int slot, Action<int>? onDispose = null)
    {
        Slot = slot;
        _onDispose = onDispose;
    }

    public int Slot { get; }

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _onDispose?.Invoke(Slot);
        }
    }
}
