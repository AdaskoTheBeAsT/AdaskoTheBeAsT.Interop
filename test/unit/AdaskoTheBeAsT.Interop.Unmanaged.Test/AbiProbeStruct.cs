using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[StructLayout(LayoutKind.Sequential)]
internal struct AbiProbeStruct
{
    public byte Tag;
    public int Count;
    public nint Ptr;
    public nuint Length;
    public ulong Generation;
}
