using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[StructLayout(LayoutKind.Sequential)]
internal struct AcctStatsStruct
{
    public int ParentAllocs;
    public int ParentFrees;
    public int ChildAllocs;
    public int ChildFrees;
    public int LiveParents;
    public int LiveChildren;
    public int Violations;
}
