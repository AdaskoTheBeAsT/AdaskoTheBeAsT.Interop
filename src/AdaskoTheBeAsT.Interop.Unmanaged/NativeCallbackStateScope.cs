using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound scope returned by <see cref="NativeCallbackStateSlot{TState}.Push(TState)"/> that restores the
/// previous thread-local callback state on disposal.
/// </summary>
/// <typeparam name="TState">Type of callback state associated with the slot.</typeparam>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeCallbackStateScope<TState>
{
    private readonly NativeCallbackStateSlotEntry<TState> _previous;
    private NativeCallbackStateSlot<TState>? _slot;

    internal NativeCallbackStateScope(
        NativeCallbackStateSlot<TState> slot,
        NativeCallbackStateSlotEntry<TState> previous)
    {
        _slot = slot;
        _previous = previous;
    }

    /// <summary>
    /// Gets a value indicating whether this scope is still active and has not yet been disposed.
    /// </summary>
    public readonly bool IsActive => _slot is not null;

    /// <summary>
    /// Restores the previously active callback state on the current thread. Idempotent on repeated calls.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        var slot = _slot;
        if (slot is null)
        {
            return;
        }

        _slot = null;
        slot.Restore(_previous);
    }
}
