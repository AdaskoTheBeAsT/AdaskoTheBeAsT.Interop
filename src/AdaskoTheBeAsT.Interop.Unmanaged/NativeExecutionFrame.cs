using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Zero-allocation, stack-bound, thread-affine execution guard frame that captures the caller's
/// floating-point control state and thread error mode, clears pending floating-point exceptions
/// before restoring control words, and restores thread error mode on disposal.
/// </summary>
/// <remarks>
/// A <see langword="default"/> <see cref="NativeExecutionFrame"/> represents an inactive no-op frame
/// whose <see cref="Dispose"/> method returns immediately, enabling conditional guarding
/// (<c>using var guard = useGuard ? NativeExecutionGuard.EnterFrame() : default;</c>) with zero heap allocation.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeExecutionFrame
{
    private readonly NativeExecutionState _state;
    private bool _active;

    internal NativeExecutionFrame(NativeExecutionState state)
    {
        _state = state;
        _active = true;
    }

    /// <summary>
    /// Gets the managed thread ID of the thread that entered this execution frame,
    /// or <c>0</c> for a <see langword="default"/> inactive frame.
    /// </summary>
    public readonly int OwnerThreadId => _state.OwnerThreadId;

    /// <summary>
    /// Gets a value indicating whether this frame is currently active and has not been disposed.
    /// </summary>
    public readonly bool IsActive => _active;

    /// <summary>
    /// Clears pending floating-point status flags and restores the caller's captured floating-point control state
    /// without ending the frame. Must be called on <see cref="OwnerThreadId"/> while the frame is active.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when called from a thread other than <see cref="OwnerThreadId"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when this frame is inactive or has already been disposed.</exception>
    public readonly void RestoreFloatingPointState()
    {
        if (!_active)
        {
            throw new ObjectDisposedException(nameof(NativeExecutionFrame));
        }

        _state.EnsureOwningThread(nameof(NativeExecutionFrame));
        _state.RestoreFloatingPoint();
    }

    /// <summary>
    /// Clears pending floating-point exceptions, restores the caller's captured floating-point control modes,
    /// and restores the caller's thread error mode. Idempotent on repeated calls and a no-op on a <see langword="default"/> frame.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when called from a thread other than <see cref="OwnerThreadId"/>.
    /// </exception>
    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        _state.EnsureOwningThread(nameof(NativeExecutionFrame));
        _active = false;
        _state.RestoreAll();
    }
}
