using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class GeneratedDefaultAndAlternateNamesApi
{
#pragma warning disable SA1300 // Intentionally matches native C export symbol name for parameterless [NativeExport] test.
    [NativeExport]
    internal partial int fixture_add(int a, int b);
#pragma warning restore SA1300

    [NativeExport("nonexistent_primary_symbol", AlternateNames = ["also_missing", nameof(fixture_add)])]
    internal partial int AddViaAlternate(int a, int b);

    [NativeExport("nonexistent_opt_a", AlternateNames = ["fixture_optional_tag"], Optional = true)]
    internal partial int OptionalTagViaAlternate();

    [NativeExport("nonexistent_opt_b", AlternateNames = ["also_missing_opt"], Optional = true)]
    internal partial int MissingOptionalWithAlternates();
}
