namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Disposable lease representing a concurrency slot and/or byte-budget reservation
/// acquired from an <see cref="ExecutionBudgetGate"/>.
/// </summary>
public sealed class ExecutionBudgetLease : IDisposable
{
    private readonly ExecutionBudgetGate _gate;
    private int _disposed;

    internal ExecutionBudgetLease(
        ExecutionBudgetGate gate,
        bool holdsSlot,
        long reservedBytes)
    {
        _gate = gate;
        HoldsSlot = holdsSlot;
        ReservedBytes = reservedBytes;
    }

    /// <summary>
    /// Gets a value indicating whether this lease holds a concurrency slot.
    /// </summary>
    public bool HoldsSlot { get; }

    /// <summary>
    /// Gets the number of bytes reserved by this lease.
    /// </summary>
    public long ReservedBytes { get; }

    /// <summary>
    /// Gets a value indicating whether this lease has been released.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Releases the reserved concurrency slot and/or byte budget back to the gate.
    /// Safe to call multiple times.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _gate.Release(HoldsSlot, ReservedBytes);
        }
    }
}
