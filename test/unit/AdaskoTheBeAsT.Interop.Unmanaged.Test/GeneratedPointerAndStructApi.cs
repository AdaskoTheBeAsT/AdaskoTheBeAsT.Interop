using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

[NativeApi(CallingConvention.Cdecl)]
[SuppressMessage("Sonar", "S6640", Justification = "Exercises unsafe raw pointer exports against the test native C fixture.")]
internal sealed partial class GeneratedPointerAndStructApi
{
    [NativeExport("fixture_increment")]
    internal unsafe partial void Increment(int* value);

    [NativeExport("fixture_echo")]
    internal unsafe partial void* Echo(void* value);

    [NativeExport("fixture_pair")]
    internal partial FixturePair IncrementPair(FixturePair value);

    [NativeExport("fixture_utf8_fnv1a")]
    internal unsafe partial uint HashUtf8(byte* data, nuint length);
}
