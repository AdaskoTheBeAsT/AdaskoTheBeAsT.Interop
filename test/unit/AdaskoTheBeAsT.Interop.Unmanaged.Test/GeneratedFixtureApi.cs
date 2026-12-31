using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedFixtureApi
{
    [NativeExport("fixture_add")]
    internal partial int Add(int a, int b);

    [NativeExport("fixture_add")]
    internal partial int AddAlias(int first, int second);

    [NativeExport("fixture_add_stdcall", CallingConvention = CallingConvention.StdCall)]
    internal partial int AddStdCall(int a, int b);

    [NativeExport("fixture_mul_stdcall", CallingConvention = CallingConvention.StdCall)]
    internal partial int MulStdCall(int a, int b);

    [NativeExport("fixture_counter")]
    internal partial int NextCounter();

    [NativeExport("fixture_optional_tag", Optional = true)]
    internal partial int OptionalTag();

    [NativeExport("fixture_definitely_missing_optional", Optional = true)]
    internal partial void MissingOptional();
}
