namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Immutable point-in-time snapshot of an <see cref="ExecutionBudgetGate"/>'s
/// active concurrency and byte reservations.
/// </summary>
/// <param name="activeOperations">Number of currently active operation slots.</param>
/// <param name="maxConcurrentOperations">Configured maximum concurrent slots, or <c>0</c> when unlimited.</param>
/// <param name="reservedBytes">Aggregate bytes currently reserved across active leases.</param>
/// <param name="maxTotalBytes">Configured aggregate byte cap, or <c>0</c> when unlimited.</param>
/// <param name="maxBytesPerReservation">Configured per-reservation byte cap, or <c>0</c> when unlimited.</param>
public sealed class ExecutionBudgetSnapshot(
    int activeOperations,
    int maxConcurrentOperations,
    long reservedBytes,
    long maxTotalBytes,
    long maxBytesPerReservation)
{
    /// <summary>Gets the number of currently active operation slots.</summary>
    public int ActiveOperations { get; } = activeOperations;

    /// <summary>Gets the configured maximum concurrent operation slots, or <c>0</c> when unlimited.</summary>
    public int MaxConcurrentOperations { get; } = maxConcurrentOperations;

    /// <summary>Gets the aggregate bytes currently reserved across active leases.</summary>
    public long ReservedBytes { get; } = reservedBytes;

    /// <summary>Gets the configured aggregate byte cap, or <c>0</c> when unlimited.</summary>
    public long MaxTotalBytes { get; } = maxTotalBytes;

    /// <summary>Gets the configured per-reservation byte cap, or <c>0</c> when unlimited.</summary>
    public long MaxBytesPerReservation { get; } = maxBytesPerReservation;
}
