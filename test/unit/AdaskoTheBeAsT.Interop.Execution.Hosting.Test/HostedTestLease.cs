namespace AdaskoTheBeAsT.Interop.Execution.Hosting.Test;

internal sealed class HostedTestLease(int slot, Action<int>? onDispose = null) : IDisposable
{
    private int _disposed;

    public int Slot { get; } = slot;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            onDispose?.Invoke(Slot);
        }
    }
}
