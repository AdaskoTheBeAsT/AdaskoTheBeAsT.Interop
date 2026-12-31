using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.StdCall, SetLastError = true)]
internal sealed partial class GeneratedKernel32LastErrorApi
{
    [NativeExport("SetLastError")]
    internal partial void SetLastErrorValue(uint errorCode);

#pragma warning disable MA0038 // [NativeExport] partial methods bind to instance function-pointer fields.
    [NativeExport("SetLastError", SetLastError = false)]
    internal partial void SetLastErrorWithoutCapture(uint errorCode);
#pragma warning restore MA0038
}
