using System;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Disposable lease representing an acquired <see cref="NativeRuntimeOwnership"/> claim.
/// </summary>
public sealed class NativeRuntimeOwnershipLease : IDisposable
{
    private readonly NativeRuntimeOwnership _ownership;
    private readonly object _owner;
    private int _disposed;

    internal NativeRuntimeOwnershipLease(
        NativeRuntimeOwnership ownership,
        object owner)
    {
        _ownership = ownership;
        _owner = owner;
    }

    /// <summary>
    /// Gets a value indicating whether this lease has been released.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Permanently poisons the underlying <see cref="NativeRuntimeOwnership"/> gate.
    /// </summary>
    /// <param name="cause">Optional root-cause exception.</param>
    public void Poison(Exception? cause = null)
    {
        _ownership.Poison(cause);
    }

    /// <summary>
    /// Releases the underlying ownership claim. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _ownership.Release(_owner);
        }
    }
}
