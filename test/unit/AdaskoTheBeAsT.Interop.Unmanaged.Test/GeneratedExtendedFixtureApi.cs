using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedExtendedFixtureApi
{
    [NativeExport("fixture_increment")]
    internal partial void IncrementRef(ref int value);

    [NativeExport("fixture_get_abi_layout")]
    internal partial void GetAbiLayout(out AbiLayoutStruct layout);

    [NativeExport("fixture_check_abi_probe")]
    internal partial int CheckAbiProbe(in AbiProbeStruct probe, out ulong checksum);

    [NativeExport("fixture_utf8_strlen")]
    internal partial int Utf8StrLen([NativeUtf8] string? text);
}
