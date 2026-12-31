using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedMissingRequiredApi
{
#pragma warning disable MA0038 // [NativeExport] partial methods bind to instance function-pointer fields.
    [NativeExport("fixture_missing_required_symbol")]
    internal partial int MissingRequired();
#pragma warning restore MA0038
}
