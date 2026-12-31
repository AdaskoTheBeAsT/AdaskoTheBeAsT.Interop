using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedMissingRequiredApi
{
    [NativeExport("fixture_missing_required_symbol")]
    internal partial int MissingRequired();
}
