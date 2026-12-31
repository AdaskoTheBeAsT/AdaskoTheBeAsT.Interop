using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class GeneratedKernel32StringApi
{
    [NativeExport("lstrlenW")]
    internal partial int StrLenWide([NativeUtf16] string? text);

    [NativeExport("lstrlenA")]
    internal partial int StrLenAnsi([NativeAnsi] string? text);

    [NativeExport("lstrlenA")]
    internal partial int StrLenAnsiLossy([NativeAnsi(Strict = false)] string? text);

    [NativeExport("GetModuleHandleW")]
    internal partial nint GetModuleHandleWide([NativeUtf16] string? moduleName);

    [NativeExport("GetModuleHandleA")]
    internal partial nint GetModuleHandleAnsi([NativeAnsi] string? moduleName);
}
