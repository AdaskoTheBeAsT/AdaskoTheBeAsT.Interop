using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-static single-slot pool for reusable synchronous native callback state objects, eliminating per-call
/// heap allocations on hot reverse-interop boundaries while staying safe under same-thread reentrancy.
/// </summary>
/// <typeparam name="TState">Reusable callback state reference type.</typeparam>
[SuppressMessage(
    "Design",
    "MA0018:Do not declare static members on generic types",
    Justification = "Per-TState static pool provides zero-boxing thread-static callback state reuse without requiring a non-generic wrapper.")]
public static class NativeCallbackStatePool<TState>
    where TState : class, new()
{
    [ThreadStatic]
    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Per-TState thread-static single-slot cache reuses callback state instances without boxing or per-call allocation.")]
    private static TState? _cached;

    /// <summary>
    /// Rents a cached <typeparamref name="TState"/> instance for the current thread, or creates a new instance
    /// when the thread-local cache slot is empty (including during nested reentrant callbacks).
    /// </summary>
    /// <returns>A <typeparamref name="TState"/> instance owned exclusively by the caller until returned.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TState Rent()
    {
        var state = _cached;
        if (state is not null)
        {
            _cached = null;
            return state;
        }

        return Create();
    }

    /// <summary>
    /// Rents a <typeparamref name="TState"/> instance wrapped in a stack-bound RAII lease that automatically
    /// invokes <paramref name="reset"/> (when supplied) and returns the instance to the thread-local pool on disposal.
    /// </summary>
    /// <param name="reset">
    /// Optional delegate invoked during disposal to clear references and reset any
    /// <see cref="NativeCallbackExceptionBoundary"/> before caching. Pass a static delegate to avoid closure allocations.
    /// </param>
    /// <returns>A disposable <see cref="NativeCallbackStatePoolLease{TState}"/> owning the rented instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NativeCallbackStatePoolLease<TState> RentLease(Action<TState>? reset = null)
    {
        return new NativeCallbackStatePoolLease<TState>(Rent(), reset);
    }

    /// <summary>
    /// Returns a previously rented <typeparamref name="TState"/> instance to the current thread's cache slot
    /// if the slot is currently empty. Callers must clear managed references and exception state before returning.
    /// </summary>
    /// <param name="state">State instance to return to the thread-local pool.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Return(TState state)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(state);
#else
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }
#endif

        _cached ??= state;
    }

    /// <summary>
    /// Resets <paramref name="state"/> via <paramref name="reset"/> and returns it to the current thread's cache slot.
    /// If <paramref name="reset"/> throws, the instance is not returned to the cache.
    /// </summary>
    /// <param name="state">State instance to reset and return.</param>
    /// <param name="reset">Reset action invoked before caching.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Return(
        TState state,
        Action<TState> reset)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(reset);
#else
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (reset is null)
        {
            throw new ArgumentNullException(nameof(reset));
        }
#endif

        reset(state);
        _cached ??= state;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static TState Create() => new();
}
