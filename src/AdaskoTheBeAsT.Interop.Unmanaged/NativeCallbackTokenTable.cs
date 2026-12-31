using System;
using System.Collections.Generic;
using System.Globalization;
#if NET10_0_OR_GREATER
using System.Threading;
#endif

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-safe, generation-guarded token table mapping opaque <see cref="NativeCallbackToken"/> values to managed
/// operation state without per-operation <c>GCHandle</c> dereferencing on stale or duplicate native callbacks.
/// </summary>
/// <typeparam name="TState">Managed state associated with each registered operation.</typeparam>
/// <remarks>
/// Slots track both explicit owner references (such as submission frame, native ownership, cancellation, and managed
/// consumption) and currently executing callbacks. A slot is never recycled or cleared while any owner reference
/// remains or while any callback is still executing, preventing premature identity reuse across concurrent requests.
/// </remarks>
public sealed class NativeCallbackTokenTable<TState>
{
#if NET10_0_OR_GREATER
    private readonly Lock _syncRoot = new();
#else
    private readonly object _syncRoot = new();
#endif
    private readonly Action<TState>? _onRecycled;
    private readonly Stack<int> _freeSlots = new();

    private NativeCallbackTokenSlot<TState>[] _slots;
    private int _highWaterMark;
    private int _activeCount;
    private int _inFlightCallbackCount;
    private long _totalRegisteredCount;
    private long _totalRecycledCount;
    private long _staleLookupCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeCallbackTokenTable{TState}"/> class.
    /// </summary>
    /// <param name="initialCapacity">Initial slot array capacity (must be positive).</param>
    /// <param name="onRecycled">
    /// Optional callback invoked outside the table lock once all owner references and in-flight callbacks
    /// for a token have relinquished access and the slot has been recycled.
    /// </param>
    public NativeCallbackTokenTable(
        int initialCapacity = 64,
        Action<TState>? onRecycled = null)
    {
        if (initialCapacity <= 0 || initialCapacity > NativeCallbackToken.MaxSlotCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialCapacity),
                initialCapacity,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Initial capacity must be between 1 and {0}.",
                    NativeCallbackToken.MaxSlotCapacity));
        }

        _slots = new NativeCallbackTokenSlot<TState>[initialCapacity];
        _onRecycled = onRecycled;
    }

    /// <summary>
    /// Gets the number of currently allocated slots (including slots awaiting in-flight callback completion).
    /// </summary>
    public int ActiveCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _activeCount;
            }
        }
    }

    /// <summary>
    /// Gets the number of native callbacks currently executing inside an active <see cref="NativeCallbackLease{TState}"/>.
    /// </summary>
    public int InFlightCallbackCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _inFlightCallbackCount;
            }
        }
    }

    /// <summary>
    /// Gets the cumulative count of tokens registered in this table.
    /// </summary>
    public long TotalRegisteredCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _totalRegisteredCount;
            }
        }
    }

    /// <summary>
    /// Gets the cumulative count of slots fully recycled after all owners and in-flight callbacks finished.
    /// </summary>
    public long TotalRecycledCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _totalRecycledCount;
            }
        }
    }

    /// <summary>
    /// Gets the cumulative count of stale, invalid, or duplicate token lookup attempts rejected by this table.
    /// </summary>
    public long StaleLookupCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _staleLookupCount;
            }
        }
    }

    /// <summary>
    /// Registers <paramref name="state"/> in a fresh or recycled slot with an advanced generation and returns
    /// its opaque <see cref="NativeCallbackToken"/>.
    /// </summary>
    /// <param name="state">Managed state associated with the operation.</param>
    /// <param name="initialOwnerCount">
    /// Positive initial owner reference count (for example, <c>2</c> when both the submission frame and native
    /// callback independently own access before recycling).
    /// </param>
    /// <returns>A newly issued, generation-guarded <see cref="NativeCallbackToken"/>.</returns>
    public NativeCallbackToken Register(
        TState state,
        int initialOwnerCount = 1)
    {
        if (initialOwnerCount <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialOwnerCount),
                initialOwnerCount,
                "Initial owner count must be positive.");
        }

        lock (_syncRoot)
        {
            int slotIndex;
            if (_freeSlots.Count > 0)
            {
                slotIndex = _freeSlots.Pop();
            }
            else
            {
                if (_highWaterMark >= NativeCallbackToken.MaxSlotCapacity)
                {
                    throw new InvalidOperationException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Native callback token table reached the maximum concurrent slot capacity ({0}) for this architecture.",
                            NativeCallbackToken.MaxSlotCapacity));
                }

                if (_highWaterMark == _slots.Length)
                {
                    var nextLength = (int)Math.Min(
                        (long)_slots.Length * 2L,
                        NativeCallbackToken.MaxSlotCapacity);
                    Array.Resize(ref _slots, nextLength);
                }

                slotIndex = _highWaterMark++;
            }

            ref var slot = ref _slots[slotIndex];
            slot.Generation = NativeCallbackToken.NextGeneration(slot.Generation);
            slot.State = state;
            slot.OwnerRefs = initialOwnerCount;
            slot.ActiveCallbacks = 0;
            slot.IsAllocated = true;

            _activeCount++;
            _totalRegisteredCount++;

            return NativeCallbackToken.Encode(slotIndex, slot.Generation);
        }
    }

    /// <summary>
    /// Increments the owner reference count for an active <paramref name="token"/> whose owner count is still positive.
    /// </summary>
    /// <param name="token">Token previously returned by <see cref="Register"/>.</param>
    /// <returns><see langword="true"/> if the token is still live and retained; otherwise <see langword="false"/>.</returns>
    public bool TryRetain(NativeCallbackToken token)
    {
        if (!NativeCallbackToken.TryDecode(token, out var slotIndex, out var generation))
        {
            IncrementStaleLookup();
            return false;
        }

        lock (_syncRoot)
        {
            if (!IsLiveSlotLocked(slotIndex, generation))
            {
                _staleLookupCount++;
                return false;
            }

            _slots[slotIndex].OwnerRefs = checked(_slots[slotIndex].OwnerRefs + 1);
            return true;
        }
    }

    /// <summary>
    /// Attempts to enter a native callback execution scope for <paramref name="token"/>, keeping the slot and its
    /// managed state alive until the returned <see cref="NativeCallbackLease{TState}"/> is disposed.
    /// </summary>
    /// <param name="token">Opaque token supplied by native code.</param>
    /// <param name="lease">When this method returns <see langword="true"/>, receives an active stack-bound lease.</param>
    /// <returns>
    /// <see langword="true"/> if the token matched an allocated slot with matching generation and remaining ownership;
    /// otherwise <see langword="false"/> (stale, invalid, or duplicate token).
    /// </returns>
    public bool TryEnterCallback(
        NativeCallbackToken token,
        out NativeCallbackLease<TState> lease)
    {
        if (!NativeCallbackToken.TryDecode(token, out var slotIndex, out var generation))
        {
            IncrementStaleLookup();
            lease = default;
            return false;
        }

        lock (_syncRoot)
        {
            if (!IsLiveSlotLocked(slotIndex, generation))
            {
                _staleLookupCount++;
                lease = default;
                return false;
            }

            ref var slot = ref _slots[slotIndex];
            slot.ActiveCallbacks++;
            _inFlightCallbackCount++;
            lease = new NativeCallbackLease<TState>(this, token, slot.State!);
            return true;
        }
    }

    /// <summary>
    /// Attempts to read the managed state for a live <paramref name="token"/> without entering a callback scope.
    /// </summary>
    /// <param name="token">Opaque token to resolve.</param>
    /// <param name="state">When this method returns <see langword="true"/>, receives the associated state.</param>
    /// <returns><see langword="true"/> when the token resolves to an allocated slot with matching generation.</returns>
    public bool TryResolve(
        NativeCallbackToken token,
        out TState? state)
    {
        if (!NativeCallbackToken.TryDecode(token, out var slotIndex, out var generation))
        {
            IncrementStaleLookup();
            state = default;
            return false;
        }

        lock (_syncRoot)
        {
            if (!IsLiveSlotLocked(slotIndex, generation))
            {
                _staleLookupCount++;
                state = default;
                return false;
            }

            state = _slots[slotIndex].State;
            return true;
        }
    }

    /// <summary>
    /// Releases <paramref name="count"/> owner references for <paramref name="token"/>.
    /// When the remaining owner count reaches zero and no callbacks are currently executing for the slot,
    /// the slot is recycled immediately; otherwise recycling is deferred until the last in-flight callback exits.
    /// </summary>
    /// <param name="token">Opaque token whose owner reference is being released.</param>
    /// <param name="count">Number of owner references to release (defaults to <c>1</c>).</param>
    /// <returns>
    /// <see langword="true"/> if the token matched an allocated slot with remaining owner references;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public bool Release(
        NativeCallbackToken token,
        int count = 1)
    {
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Release count must be positive.");
        }

        if (!NativeCallbackToken.TryDecode(token, out var slotIndex, out var generation))
        {
            IncrementStaleLookup();
            return false;
        }

        var shouldNotifyRecycle = false;
        TState? recycledState = default;

        lock (_syncRoot)
        {
            if (!IsLiveSlotLocked(slotIndex, generation))
            {
                _staleLookupCount++;
                return false;
            }

            ref var slot = ref _slots[slotIndex];
            slot.OwnerRefs = count >= slot.OwnerRefs ? 0 : slot.OwnerRefs - count;

            if (slot.OwnerRefs == 0 && slot.ActiveCallbacks == 0)
            {
                recycledState = RecycleSlotLocked(slotIndex);
                shouldNotifyRecycle = true;
            }
        }

        if (shouldNotifyRecycle)
        {
            _onRecycled?.Invoke(recycledState!);
        }

        return true;
    }

    /// <summary>
    /// Releases all remaining owner references for <paramref name="token"/> (for example, on immediate native
    /// rejection where the ABI guarantees no subsequent callback will arrive).
    /// </summary>
    /// <param name="token">Opaque token to revoke.</param>
    /// <returns><see langword="true"/> if the token matched a live slot; otherwise <see langword="false"/>.</returns>
    public bool ReleaseAll(NativeCallbackToken token)
    {
        return Release(token, int.MaxValue);
    }

    /// <summary>
    /// Drains and recycles all allocated slots that have no callbacks currently executing, invoking
    /// <paramref name="onDrain"/> for each drained state outside the table lock.
    /// Intended for post-quiescence cleanup during shutdown.
    /// </summary>
    /// <param name="onDrain">Optional action invoked for each drained state before recycling notifications run.</param>
    /// <returns>The number of slots drained.</returns>
    public int DrainIdle(Action<TState>? onDrain = null)
    {
        List<TState>? drained = null;

        lock (_syncRoot)
        {
            for (var i = 0; i < _highWaterMark; i++)
            {
                ref var slot = ref _slots[i];
                if (!slot.IsAllocated || slot.ActiveCallbacks > 0)
                {
                    continue;
                }

                slot.OwnerRefs = 0;
                var state = RecycleSlotLocked(i);
                drained ??= [];
                drained.Add(state);
            }
        }

        if (drained is null)
        {
            return 0;
        }

        for (var i = 0; i < drained.Count; i++)
        {
            var state = drained[i];
            onDrain?.Invoke(state);
            _onRecycled?.Invoke(state);
        }

        return drained.Count;
    }

    internal void EndCallback(NativeCallbackToken token)
    {
        if (!NativeCallbackToken.TryDecode(token, out var slotIndex, out var generation))
        {
            return;
        }

        var shouldNotifyRecycle = false;
        TState? recycledState = default;

        lock (_syncRoot)
        {
            if (slotIndex >= _highWaterMark)
            {
                return;
            }

            ref var slot = ref _slots[slotIndex];
            if (!slot.IsAllocated || slot.Generation != generation || slot.ActiveCallbacks <= 0)
            {
                return;
            }

            slot.ActiveCallbacks--;
            _inFlightCallbackCount--;

            if (slot.OwnerRefs == 0 && slot.ActiveCallbacks == 0)
            {
                recycledState = RecycleSlotLocked(slotIndex);
                shouldNotifyRecycle = true;
            }
        }

        if (shouldNotifyRecycle)
        {
            _onRecycled?.Invoke(recycledState!);
        }
    }

    private bool IsLiveSlotLocked(
        int slotIndex,
        uint generation)
    {
        if (slotIndex < 0 || slotIndex >= _highWaterMark)
        {
            return false;
        }

        ref var slot = ref _slots[slotIndex];
        return slot.IsAllocated && slot.Generation == generation && slot.OwnerRefs > 0;
    }

    private TState RecycleSlotLocked(int slotIndex)
    {
        ref var slot = ref _slots[slotIndex];
        var recycledState = slot.State!;
        slot.State = default;
        slot.IsAllocated = false;
        slot.OwnerRefs = 0;
        slot.ActiveCallbacks = 0;

        _activeCount--;
        _totalRecycledCount++;
        _freeSlots.Push(slotIndex);
        return recycledState;
    }

    private void IncrementStaleLookup()
    {
        lock (_syncRoot)
        {
            _staleLookupCount++;
        }
    }
}
