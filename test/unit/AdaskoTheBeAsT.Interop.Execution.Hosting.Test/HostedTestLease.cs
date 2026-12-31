namespace AdaskoTheBeAsT.Interop.Execution.Hosting.Test;

internal sealed class HostedTestLease : IDisposable
{
    private readonly Action<int>? _onDispose;
    private int _disposed;

    public HostedTestLease(int slot, Action<int>? onDispose = null)
    {
        Slot = slot;
        _onDispose = onDispose;
    }

    public int Slot { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _onDispose?.Invoke(Slot);
        }
    }
}
