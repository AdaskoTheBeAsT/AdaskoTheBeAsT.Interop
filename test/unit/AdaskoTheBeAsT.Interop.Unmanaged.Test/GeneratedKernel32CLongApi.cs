#if NET10_0_OR_GREATER
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class GeneratedKernel32CLongApi
{
    [NativeExport("lstrlenA")]
    internal partial CLong StrLenAnsiCLong([NativeAnsi] string? text);
}
#endif
