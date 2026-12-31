using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedCustomCtorApi
{
    internal GeneratedCustomCtorApi(UnmanagedLibrary library)
    {
        InitializeNativeExports(library);
    }

    private GeneratedCustomCtorApi()
    {
    }

    internal static GeneratedCustomCtorApi CreateUninitialized() => new();

    [NativeExport("fixture_add")]
    internal partial int Add(int a, int b);
}
