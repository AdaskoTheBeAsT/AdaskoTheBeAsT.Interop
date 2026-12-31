using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound active callback lease returned by <see cref="NativeCallbackTokenTable{TState}.TryEnterCallback"/>.
/// Keeps the slot and managed state pinned against recycling until disposed.
/// </summary>
/// <typeparam name="TState">Managed state type stored in the owning token table.</typeparam>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeCallbackLease<TState>
{
    private NativeCallbackTokenTable<TState>? _table;

    internal NativeCallbackLease(
        NativeCallbackTokenTable<TState> table,
        NativeCallbackToken token,
        TState state)
    {
        _table = table;
        Token = token;
        State = state;
    }

    /// <summary>
    /// Gets the token associated with this callback invocation.
    /// </summary>
    public NativeCallbackToken Token { get; }

    /// <summary>
    /// Gets the managed state resolved for this callback invocation.
    /// </summary>
    public TState State { get; }

    /// <summary>
    /// Gets a value indicating whether this lease is still active.
    /// </summary>
    public readonly bool IsActive => _table is not null;

    /// <summary>
    /// Releases <paramref name="count"/> owner references on the underlying token while keeping the slot
    /// alive through the remainder of this callback scope.
    /// </summary>
    /// <param name="count">Number of owner references to release (defaults to <c>1</c>).</param>
    /// <returns><see langword="true"/> if the owner reference was released; otherwise <see langword="false"/>.</returns>
    public readonly bool ReleaseOwner(int count = 1)
    {
        return _table?.Release(Token, count) ?? false;
    }

    /// <summary>
    /// Completes the callback execution scope and recycles the slot if all owner references have been released.
    /// Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        var table = _table;
        if (table is null)
        {
            return;
        }

        _table = null;
        table.EndCallback(Token);
    }
}
