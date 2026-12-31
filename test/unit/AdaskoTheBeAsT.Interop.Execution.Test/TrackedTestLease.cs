namespace AdaskoTheBeAsT.Interop.Execution.Test;

internal sealed class TrackedTestLease(int slotIndex, Action<int>? onDispose = null) : IDisposable
{
    private int _disposedCount;

    public int SlotIndex { get; } = slotIndex;

    public int DisposedCount => Volatile.Read(ref _disposedCount);

    public void Dispose()
    {
        if (Interlocked.Increment(ref _disposedCount) == 1)
        {
            onDispose?.Invoke(SlotIndex);
        }
    }
}
