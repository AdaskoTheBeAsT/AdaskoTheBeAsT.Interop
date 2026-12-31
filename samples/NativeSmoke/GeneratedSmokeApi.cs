using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

namespace NativeSmoke;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedSmokeApi
{
    [NativeExport("fixture_add")]
    internal partial int Add(int a, int b);

    [NativeExport("fixture_add_stdcall", CallingConvention = CallingConvention.StdCall)]
    internal partial int AddStdCall(int a, int b);

    [NativeExport("fixture_optional_tag", Optional = true)]
    internal partial int OptionalTag();

    [NativeExport("fixture_missing_smoke_opt", Optional = true)]
    internal partial void MissingOptional();
}
