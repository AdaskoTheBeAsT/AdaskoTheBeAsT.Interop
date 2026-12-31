using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

[StructLayout(LayoutKind.Auto)]
internal struct NativeCallbackTokenSlot<TState>
{
    public uint Generation { get; set; }

    public TState? State { get; set; }

    public int OwnerRefs { get; set; }

    public int ActiveCallbacks { get; set; }

    public bool IsAllocated { get; set; }
}
