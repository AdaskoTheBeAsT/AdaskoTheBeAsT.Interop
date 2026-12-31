using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Thread-safe admission gate enforcing optional concurrency-slot limits and
/// overflow-safe aggregate/per-reservation byte budgets backed by idempotent
/// <see cref="ExecutionBudgetLease"/> handles.
/// </summary>
public sealed class ExecutionBudgetGate
{
#if NET9_0_OR_GREATER
    private readonly Lock _syncRoot = new();
#else
    private readonly object _syncRoot = new();
#endif
    private int _activeOperations;
    private long _reservedBytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionBudgetGate"/> class.
    /// </summary>
    /// <param name="maxConcurrentOperations">
    /// Maximum simultaneous operation slots, or <c>0</c> for unlimited concurrency.
    /// Must not be negative.
    /// </param>
    /// <param name="maxTotalBytes">
    /// Maximum aggregate bytes reserved concurrently across all active leases, or
    /// <c>0</c> for unlimited aggregate bytes. Must not be negative.
    /// </param>
    /// <param name="maxBytesPerReservation">
    /// Maximum bytes allowed in a single reservation, or <c>0</c> for no
    /// per-reservation cap beyond <paramref name="maxTotalBytes"/>. Must not be
    /// negative, and when both <paramref name="maxTotalBytes"/> and
    /// <paramref name="maxBytesPerReservation"/> are positive, must not exceed
    /// <paramref name="maxTotalBytes"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">One of the configured limits is out of range.</exception>
    public ExecutionBudgetGate(
        int maxConcurrentOperations = 0,
        long maxTotalBytes = 0,
        long maxBytesPerReservation = 0)
    {
#if NET10_0_OR_GREATER
        ArgumentOutOfRangeException.ThrowIfNegative(maxConcurrentOperations);
        ArgumentOutOfRangeException.ThrowIfNegative(maxTotalBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytesPerReservation);
#else
        if (maxConcurrentOperations < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxConcurrentOperations));
        }

        if (maxTotalBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTotalBytes));
        }

        if (maxBytesPerReservation < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytesPerReservation));
        }
#endif

        if (maxTotalBytes > 0 && maxBytesPerReservation > maxTotalBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxBytesPerReservation),
                "The per-reservation byte cap must not exceed the aggregate byte budget.");
        }

        MaxConcurrentOperations = maxConcurrentOperations;
        MaxTotalBytes = maxTotalBytes;
        MaxBytesPerReservation = maxBytesPerReservation;
    }

    /// <summary>Gets the configured maximum concurrent operation slots, or <c>0</c> when unlimited.</summary>
    public int MaxConcurrentOperations { get; }

    /// <summary>Gets the configured aggregate byte budget, or <c>0</c> when unlimited.</summary>
    public long MaxTotalBytes { get; }

    /// <summary>Gets the configured per-reservation byte cap, or <c>0</c> when unlimited.</summary>
    public long MaxBytesPerReservation { get; }

    /// <summary>Gets the instantaneous count of active operation slots.</summary>
    public int ActiveOperations => Volatile.Read(ref _activeOperations);

    /// <summary>Gets the instantaneous aggregate reserved bytes.</summary>
    public long ReservedBytes => Interlocked.Read(ref _reservedBytes);

    /// <summary>
    /// Captures a coherent point-in-time snapshot of this gate's reservations and limits.
    /// </summary>
    /// <returns>An <see cref="ExecutionBudgetSnapshot"/> describing the current budget state.</returns>
    public ExecutionBudgetSnapshot GetSnapshot()
    {
        lock (_syncRoot)
        {
            return new ExecutionBudgetSnapshot(
                _activeOperations,
                MaxConcurrentOperations,
                _reservedBytes,
                MaxTotalBytes,
                MaxBytesPerReservation);
        }
    }

    /// <summary>
    /// Attempts to acquire a single concurrency slot without reserving bytes.
    /// </summary>
    /// <param name="lease">
    /// When this method returns <see langword="true"/>, receives an idempotent
    /// <see cref="ExecutionBudgetLease"/> that releases the slot on disposal;
    /// otherwise <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if the slot was acquired; otherwise <see langword="false"/>.</returns>
    public bool TryAcquireSlot([NotNullWhen(true)] out ExecutionBudgetLease? lease)
    {
        lock (_syncRoot)
        {
            if (MaxConcurrentOperations > 0 && _activeOperations >= MaxConcurrentOperations)
            {
                lease = null;
                return false;
            }

            _activeOperations++;
            lease = new ExecutionBudgetLease(this, holdsSlot: true, reservedBytes: 0);
            return true;
        }
    }

    /// <summary>
    /// Attempts to reserve <paramref name="bytes"/> against the byte budget without
    /// consuming a concurrency slot.
    /// </summary>
    /// <param name="bytes">Non-negative number of bytes to reserve.</param>
    /// <param name="lease">
    /// When this method returns <see langword="true"/>, receives an idempotent
    /// <see cref="ExecutionBudgetLease"/> that releases the bytes on disposal;
    /// otherwise <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if the bytes were reserved; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public bool TryReserveBytes(long bytes, [NotNullWhen(true)] out ExecutionBudgetLease? lease)
    {
        ThrowIfNegativeBytes(bytes);

        if (MaxBytesPerReservation > 0 && bytes > MaxBytesPerReservation)
        {
            lease = null;
            return false;
        }

        lock (_syncRoot)
        {
            if (!CanReserveBytesLocked(bytes))
            {
                lease = null;
                return false;
            }

            _reservedBytes += bytes;
            lease = new ExecutionBudgetLease(this, holdsSlot: false, reservedBytes: bytes);
            return true;
        }
    }

    /// <summary>
    /// Atomically attempts to acquire both a single concurrency slot and a reservation of
    /// <paramref name="bytes"/>. If either check fails, neither resource is consumed.
    /// </summary>
    /// <param name="bytes">Non-negative number of bytes to reserve.</param>
    /// <param name="lease">
    /// When this method returns <see langword="true"/>, receives an idempotent
    /// <see cref="ExecutionBudgetLease"/> that releases both the slot and reserved bytes
    /// on disposal; otherwise <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if both the slot and byte budget were acquired; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public bool TryAcquire(long bytes, [NotNullWhen(true)] out ExecutionBudgetLease? lease)
    {
        ThrowIfNegativeBytes(bytes);

        if (MaxBytesPerReservation > 0 && bytes > MaxBytesPerReservation)
        {
            lease = null;
            return false;
        }

        lock (_syncRoot)
        {
            if ((MaxConcurrentOperations > 0 && _activeOperations >= MaxConcurrentOperations) ||
                !CanReserveBytesLocked(bytes))
            {
                lease = null;
                return false;
            }

            _activeOperations++;
            _reservedBytes += bytes;
            lease = new ExecutionBudgetLease(this, holdsSlot: true, reservedBytes: bytes);
            return true;
        }
    }

    internal void Release(bool holdsSlot, long reservedBytes)
    {
        lock (_syncRoot)
        {
            if (holdsSlot)
            {
                _activeOperations--;
            }

            _reservedBytes -= reservedBytes;
        }
    }

    private static void ThrowIfNegativeBytes(long bytes)
    {
#if NET10_0_OR_GREATER
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
#else
        if (bytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes));
        }
#endif
    }

    private bool CanReserveBytesLocked(long bytes)
    {
        if (MaxTotalBytes > 0)
        {
            return bytes <= MaxTotalBytes - _reservedBytes;
        }

        return bytes <= long.MaxValue - _reservedBytes;
    }
}
