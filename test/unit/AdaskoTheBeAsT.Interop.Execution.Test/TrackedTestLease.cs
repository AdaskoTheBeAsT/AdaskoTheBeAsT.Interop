namespace AdaskoTheBeAsT.Interop.Execution.Test;

internal sealed class TrackedTestLease : IDisposable
{
    private readonly Action<int>? _onDispose;
    private int _disposedCount;

    public TrackedTestLease(int slotIndex, Action<int>? onDispose = null)
    {
        SlotIndex = slotIndex;
        _onDispose = onDispose;
    }

    public int SlotIndex { get; }

    public int DisposedCount => Volatile.Read(ref _disposedCount);

    public void Dispose()
    {
        if (Interlocked.Increment(ref _disposedCount) == 1)
        {
            _onDispose?.Invoke(SlotIndex);
        }
    }
}
