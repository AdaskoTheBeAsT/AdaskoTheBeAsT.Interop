using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound activity scope tracking an active submission, native callback invocation, or native poll thread
/// on a <see cref="NativeCallbackShutdownCoordinator"/>.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeCallbackActivityScope
{
    private readonly NativeCallbackActivityKind _kind;
    private NativeCallbackShutdownCoordinator? _coordinator;

    internal NativeCallbackActivityScope(
        NativeCallbackShutdownCoordinator coordinator,
        NativeCallbackActivityKind kind)
    {
        _coordinator = coordinator;
        _kind = kind;
    }

    /// <summary>
    /// Gets a value indicating whether this scope is active.
    /// </summary>
    public readonly bool IsActive => _coordinator is not null;

    /// <summary>
    /// Exits the tracked activity scope and notifies the coordinator if draining. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        var coordinator = _coordinator;
        if (coordinator is null)
        {
            return;
        }

        _coordinator = null;
        coordinator.ExitActivity(_kind);
    }
}
