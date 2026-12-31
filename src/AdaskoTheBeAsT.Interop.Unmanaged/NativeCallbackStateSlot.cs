using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-local callback state carrier supporting synchronous enumeration and nested same-thread reentrant callbacks
/// with deterministic save-and-restore scoping via <see cref="Push(TState)"/>.
/// </summary>
/// <typeparam name="TState">Type of callback state associated with the current thread.</typeparam>
public sealed class NativeCallbackStateSlot<TState> : IDisposable
{
    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Per-TState slot allocation keeps thread-local storage strongly typed without boxing.")]
#if NET10_0_OR_GREATER
    private static readonly Lock _slotSync = new();
#else
    private static readonly object _slotSync = new();
#endif

    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Per-TState free list recycles slot indices within the matching typed thread-static table.")]
    private static readonly Stack<int> _freeSlotIndices = new();

    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Per-TState slot index counter indexes the matching typed thread-static array.")]
    private static int _nextSlotIndex;

    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Per-TState monotonic generation distinguishes recycled slot indices across instances.")]
    private static long _nextGeneration;

    [ThreadStatic]
    [SuppressMessage(
        "Major Code Smell",
        "S2743:Static fields should not be used in generic types",
        Justification = "Strongly typed thread-static slot array avoids boxing and ThreadLocal<T> indirection on hot native callbacks.")]
    private static NativeCallbackStateSlotEntry<TState>[]? _threadEntries;

    private readonly int _slotIndex;
    private readonly long _generation;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeCallbackStateSlot{TState}"/> class.
    /// </summary>
    public NativeCallbackStateSlot()
    {
        AllocateSlot(out _slotIndex, out _generation);
    }

    /// <summary>
    /// Gets a value indicating whether this thread currently has an active pushed callback state.
    /// </summary>
    public bool HasCurrent
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            ThrowIfDisposed();
            var entries = _threadEntries;
            var index = _slotIndex;
            return entries is not null
                && (uint)index < (uint)entries.Length
                && entries[index].OwnerGeneration == _generation;
        }
    }

    /// <summary>
    /// Gets the active callback state for the current thread, throwing <see cref="InvalidOperationException"/>
    /// if no scope is currently pushed on this thread.
    /// </summary>
    public TState Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            ThrowIfDisposed();
            var entries = _threadEntries;
            var index = _slotIndex;
            if (entries is not null && (uint)index < (uint)entries.Length)
            {
                ref var entry = ref entries[index];
                if (entry.OwnerGeneration == _generation)
                {
                    return entry.Value;
                }
            }

            return ThrowNoActiveState();
        }
    }

    /// <summary>
    /// Attempts to read the active callback state for the current thread.
    /// </summary>
    /// <param name="state">When this method returns <see langword="true"/>, contains the current thread's pushed state.</param>
    /// <returns><see langword="true"/> if a state scope is active on the current thread; otherwise <see langword="false"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetCurrent(out TState? state)
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            var entries = _threadEntries;
            var index = _slotIndex;
            if (entries is not null && (uint)index < (uint)entries.Length)
            {
                ref var entry = ref entries[index];
                if (entry.OwnerGeneration == _generation)
                {
                    state = entry.Value;
                    return true;
                }
            }
        }

        state = default;
        return false;
    }

    /// <summary>
    /// Pushes <paramref name="state"/> as the active callback state for the current thread and returns a stack-bound
    /// scope that restores the exact previous state (including nested reentrant frames) upon disposal.
    /// </summary>
    /// <param name="state">State to activate for the duration of the returned scope.</param>
    /// <returns>A disposable stack-bound <see cref="NativeCallbackStateScope{TState}"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public NativeCallbackStateScope<TState> Push(TState state)
    {
        ThrowIfDisposed();
        var index = _slotIndex;
        var entries = _threadEntries;
        if (entries is null || (uint)index >= (uint)entries.Length)
        {
            entries = GrowThreadEntries(index);
        }

        ref var entry = ref entries[index];
        var previous = entry.OwnerGeneration == _generation ? entry : default;
        entry = new NativeCallbackStateSlotEntry<TState>(_generation, state);
        return new NativeCallbackStateScope<TState>(this, previous);
    }

    /// <summary>
    /// Releases this slot and recycles its index for future instances. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        var index = _slotIndex;
        var entries = _threadEntries;
        if (entries is not null
            && (uint)index < (uint)entries.Length
            && entries[index].OwnerGeneration == _generation)
        {
            entries[index] = default;
        }

        lock (_slotSync)
        {
            _freeSlotIndices.Push(index);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Restore(NativeCallbackStateSlotEntry<TState> previous)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var index = _slotIndex;
        var entries = _threadEntries;
        if (entries is not null && (uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];
            if (entry.OwnerGeneration == _generation)
            {
                entry = previous;
            }
        }
    }

    private static void AllocateSlot(
        out int slotIndex,
        out long generation)
    {
        lock (_slotSync)
        {
            slotIndex = _freeSlotIndices.Count > 0 ? _freeSlotIndices.Pop() : _nextSlotIndex++;
            generation = ++_nextGeneration;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static NativeCallbackStateSlotEntry<TState>[] GrowThreadEntries(int requiredIndex)
    {
        var entries = _threadEntries;
        var newSize = entries is null ? 4 : entries.Length * 2;
        while (newSize <= requiredIndex)
        {
            newSize *= 2;
        }

        Array.Resize(ref entries, newSize);
        _threadEntries = entries;
        return entries;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static TState ThrowNoActiveState()
    {
        throw new InvalidOperationException("No active native callback state is pushed on the current thread.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowDisposed()
    {
        throw new ObjectDisposedException(nameof(NativeCallbackStateSlot<TState>));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            ThrowDisposed();
        }
    }
}
