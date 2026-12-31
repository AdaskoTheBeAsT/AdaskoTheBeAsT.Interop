using System.Linq;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

public sealed class NativeApiStringAndCLongTests
{
    private const string Utf16AndAnsiSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [NativeApi(CallingConvention.StdCall)]
        internal sealed partial class StringApi
        {
            [NativeExport("lstrlenW")]
            internal partial int StrLenWide([NativeUtf16] string? text);

            [NativeExport("lstrlenA")]
            internal partial int StrLenAnsi([NativeAnsi] string? text);

            [NativeExport("lstrlenA")]
            internal partial int StrLenAnsiLossy([NativeAnsi(Strict = false)] string? text);
        }
        """;

    [Fact]
    public void NativeUtf16AndNativeAnsi_CompileCleanlyInModernMode()
    {
        var outcome = GeneratorTestHarness.Run(Utf16AndAnsiSource);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();

        generated.Should().Contain("delegate* unmanaged[Stdcall]<char*, int>");
        generated.Should().Contain("delegate* unmanaged[Stdcall]<byte*, int>");
        generated.Should().Contain("NativeByteString.ValidateNoEmbeddedNull(text, nameof(text));");
        generated.Should().Contain("fixed (char* __p_0 = text)");
        generated.Should().Contain("NativeByteString.RentNullTerminatedAnsi(text, stackalloc byte[global::AdaskoTheBeAsT.Interop.Unmanaged.NativeByteString.DefaultStackBufferByteLimit]);");
        generated.Should().Contain("strict: false");
    }

    [Fact]
    public void NativeUtf16AndNativeAnsi_CompileCleanlyInFrameworkFallbackModeWithoutUnsafe()
    {
        var outcome = GeneratorTestHarness.RunFrameworkFallbackMode(Utf16AndAnsiSource, allowUnsafe: false);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();

        generated.Should().Contain("[global::System.Runtime.InteropServices.MarshalAs(global::System.Runtime.InteropServices.UnmanagedType.LPWStr)] string? text");
        generated.Should().Contain("NativeByteString.ValidateNoEmbeddedNull(text, nameof(text));");
        generated.Should().Contain("byte[]? text");
        generated.Should().Contain("NativeByteString.GetNullTerminatedAnsiByteCount(text)");
        generated.Should().Contain("NativeByteString.GetNullTerminatedAnsiByteCount(text, strict: false)");
        generated.Should().Contain("NativeByteString.WriteNullTerminatedAnsi(text, __ansi_0, 0, __ansi_len_0, truncate: false, strict: false)");
        generated.Should().NotContain("delegate* unmanaged");
    }

    [Fact]
    public void Ati0017_RejectsConflictingOrMisappliedNativeStringAttributes()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class BadStringApi
            {
                [NativeExport("a")]
                internal partial int BothUtf8AndAnsi([NativeUtf8][NativeAnsi] string text);

                [NativeExport("b")]
                internal partial int BothUtf16AndUtf8([NativeUtf16][NativeUtf8] string text);

                [NativeExport("c")]
                internal partial int Utf16OnInt([NativeUtf16] int value);

                [NativeExport("d")]
                internal partial int AnsiOnRefString([NativeAnsi] ref string value);
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        outcome.GeneratorDiagnostics.Should().HaveCount(4);
        outcome.GeneratorDiagnostics.Select(static d => d.Id).Should().AllBe("ATI0017");
        outcome.GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Ati0012_AllowsAliasingUShortPtrWithUtf16AndBytePtrWithAnsi()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class AliasStringApi
            {
                [NativeExport("wide_fn")]
                internal unsafe partial int WideRaw(ushort* text);

                [NativeExport("wide_fn")]
                internal partial int WideAttr([NativeUtf16] string? text);

                [NativeExport("ansi_fn")]
                internal unsafe partial int AnsiRaw(byte* text);

                [NativeExport("ansi_fn")]
                internal partial int AnsiAttr([NativeAnsi] string? text);
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void CLongAndCULong_AreAcceptedAsDirectParametersAndReturns()
    {
        const string validSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class CLongValidApi
            {
                [NativeExport("get_output")]
                internal partial CLong GetOutput(nint converter, out nint data);

                [NativeExport("scale_ulong")]
                internal partial CULong ScaleUnsigned(CULong value, CLong signedValue);

                [NativeExport("with_cb")]
                internal unsafe partial CLong WithCallback(delegate* unmanaged[Cdecl]<CLong, CULong> callback);
            }
            """;

        var validOutcome = GeneratorTestHarness.Run(validSource);
        validOutcome.GeneratorDiagnostics.Should().BeEmpty();
        validOutcome.CompilationErrors.Should().BeEmpty();
        var generated = validOutcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();
        generated.Should().Contain("delegate* unmanaged[Cdecl]<nint, nint*, global::System.Runtime.InteropServices.CLong>");
        generated.Should().Contain("delegate* unmanaged[Cdecl]<global::System.Runtime.InteropServices.CULong, global::System.Runtime.InteropServices.CLong, global::System.Runtime.InteropServices.CULong>");
    }

    [Fact]
    public void CLongAndCULong_AreRejectedInStructsPointersAndByRef()
    {
        const string invalidSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [StructLayout(LayoutKind.Sequential)]
            internal struct BadCLongStruct
            {
                public CLong Length;
            }

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class CLongInvalidApi
            {
                [NativeExport("bad_ref")]
                internal partial void ByRef(ref CLong value);

                [NativeExport("bad_out")]
                internal partial void ByOut(out CULong value);

                [NativeExport("bad_ptr")]
                internal unsafe partial void ByPtr(CLong* value);

                [NativeExport("bad_struct")]
                internal partial void ByStruct(BadCLongStruct value);
            }
            """;

        var invalidOutcome = GeneratorTestHarness.Run(invalidSource);
        invalidOutcome.GeneratorDiagnostics.Should().HaveCount(4);
        invalidOutcome.GeneratorDiagnostics.Select(static d => d.Id).Should().AllBe("ATI0001");
        invalidOutcome.GeneratedSources.Should().BeEmpty();
    }
}
