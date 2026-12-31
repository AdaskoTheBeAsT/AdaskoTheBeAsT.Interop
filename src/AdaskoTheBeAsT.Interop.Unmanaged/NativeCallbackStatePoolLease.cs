using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound RAII lease returned by <see cref="NativeCallbackStatePool{TState}.RentLease(Action{TState}?)"/>
/// that resets and returns the rented state instance to the thread-local pool on disposal.
/// </summary>
/// <typeparam name="TState">Reusable callback state reference type.</typeparam>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeCallbackStatePoolLease<TState>
    where TState : class, new()
{
    private readonly Action<TState>? _reset;
    private TState? _state;

    internal NativeCallbackStatePoolLease(
        TState state,
        Action<TState>? reset)
    {
        _state = state;
        _reset = reset;
    }

    /// <summary>
    /// Gets the rented callback state instance.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown if the lease has already been disposed.</exception>
    public readonly TState State
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _state ?? ThrowDisposed();
    }

    /// <summary>
    /// Gets a value indicating whether this lease is still active and has not yet been disposed.
    /// </summary>
    public readonly bool IsActive => _state is not null;

    /// <summary>
    /// Resets (when configured) and returns the rented state instance to <see cref="NativeCallbackStatePool{TState}"/>.
    /// Idempotent on repeated calls.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        var state = _state;
        if (state is null)
        {
            return;
        }

        _state = null;
        if (_reset is not null)
        {
            NativeCallbackStatePool<TState>.Return(state, _reset);
        }
        else
        {
            NativeCallbackStatePool<TState>.Return(state);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static TState ThrowDisposed()
    {
        throw new ObjectDisposedException(nameof(NativeCallbackStatePoolLease<TState>));
    }
}
