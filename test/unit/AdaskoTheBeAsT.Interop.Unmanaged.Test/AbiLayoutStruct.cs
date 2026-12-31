using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[StructLayout(LayoutKind.Sequential)]
internal struct AbiLayoutStruct
{
    public uint PointerSize;
    public uint SizeTSize;
    public uint ProbeSize;
    public uint OffsetTag;
    public uint OffsetCount;
    public uint OffsetPtr;
    public uint OffsetLength;
    public uint OffsetGeneration;
    public uint PairSize;
    public uint PairOffsetFirst;
    public uint PairOffsetSecond;
}
