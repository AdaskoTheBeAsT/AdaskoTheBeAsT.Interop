using System;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-affine execution scope that captures the caller's floating-point control state and thread error mode,
/// clears pending floating-point exceptions before restoring control words, and restores thread error mode on disposal.
/// </summary>
public sealed class NativeExecutionScope : IDisposable
{
    private readonly NativeExecutionState _state;
    private int _disposed;

    internal NativeExecutionScope(NativeExecutionState state)
    {
        _state = state;
    }

    /// <summary>
    /// Gets the managed thread ID of the thread that entered this execution scope.
    /// </summary>
    public int OwnerThreadId => _state.OwnerThreadId;

    /// <summary>
    /// Clears pending floating-point status flags and restores the caller's captured floating-point control state
    /// without ending the scope. Must be called on <see cref="OwnerThreadId"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when called from a thread other than <see cref="OwnerThreadId"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when this scope has already been disposed.</exception>
    public void RestoreFloatingPointState()
    {
        _state.EnsureOwningThread(nameof(NativeExecutionScope));
#if NET10_0_OR_GREATER
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, instance: this);
#endif
#if NET472_OR_GREATER
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(NativeExecutionScope));
        }
#endif
        _state.RestoreFloatingPoint();
    }

    /// <summary>
    /// Clears pending floating-point exceptions, restores the caller's captured floating-point control modes,
    /// and restores the caller's thread error mode. Idempotent when called repeatedly on <see cref="OwnerThreadId"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when called from a thread other than <see cref="OwnerThreadId"/>.
    /// </exception>
    public void Dispose()
    {
        _state.EnsureOwningThread(nameof(NativeExecutionScope));
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _state.RestoreAll();
    }
}
