using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

[StructLayout(LayoutKind.Auto)]
internal readonly struct NativeCallbackStateSlotEntry<TState>(
    long ownerGeneration,
    TState value)
{
    public long OwnerGeneration { get; } = ownerGeneration;

    public TState Value { get; } = value;
}
