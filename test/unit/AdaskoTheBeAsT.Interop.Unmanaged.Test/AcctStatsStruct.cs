using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AcctStatsStruct
{
    public readonly int ParentAllocs;
    public readonly int ParentFrees;
    public readonly int ChildAllocs;
    public readonly int ChildFrees;
    public readonly int LiveParents;
    public readonly int LiveChildren;
    public readonly int Violations;
}
