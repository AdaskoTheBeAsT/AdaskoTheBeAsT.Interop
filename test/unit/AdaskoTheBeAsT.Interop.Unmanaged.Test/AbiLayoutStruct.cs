using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AbiLayoutStruct
{
    public readonly uint PointerSize;
    public readonly uint SizeTSize;
    public readonly uint ProbeSize;
    public readonly uint OffsetTag;
    public readonly uint OffsetCount;
    public readonly uint OffsetPtr;
    public readonly uint OffsetLength;
    public readonly uint OffsetGeneration;
    public readonly uint PairSize;
    public readonly uint PairOffsetFirst;
    public readonly uint PairOffsetSecond;
}
