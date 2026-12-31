using System;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

public sealed class NativeApiExtendedFeaturesTests
{
    private const string ByRefAndUtf8Source = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Point2D
        {
            public int X;
            public int Y;
        }

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class ExtendedApi
        {
            [NativeExport]
            internal partial void Increment(ref int value);

            [NativeExport("fill_point")]
            internal partial void FillPoint(out Point2D point);

            [NativeExport("check_point")]
            internal partial int CheckPoint(in Point2D point, out ulong checksum);

            [NativeExport("check_point_ro")]
            internal partial int CheckPointReadOnly(ref readonly Point2D point);

            [NativeExport("set_kv")]
            internal partial int SetKeyValue([NativeUtf8] string name, [NativeUtf8] string? value);

            [NativeExport("mixed_call")]
            internal unsafe partial int MixedCall(
                [NativeUtf8] string? label,
                in Point2D point,
                out int count,
                ref byte* cursor,
                in byte* readonlyCursor);
        }
        """;

    private const string SetLastErrorSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [NativeApi(CallingConvention.StdCall, SetLastError = true)]
        internal sealed partial class Win32Api
        {
            [NativeExport("CreateThing")]
            internal partial nint InheritedLastError([NativeUtf8] string? path);

            [NativeExport("FastQuery", SetLastError = false)]
            internal partial int OverriddenNoLastError(int id);
        }

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class PosixApi
        {
            [NativeExport("open_item", SetLastError = true)]
            internal partial int PerMethodLastError([NativeUtf8] string path);
        }
        """;

    private const string DefaultAndAlternateNamesSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class FallbackApi
        {
            [NativeExport]
            internal partial int exact_symbol(int a, int b);

            [NativeExport("primary_sym", AlternateNames = ["alt_one", "alt_two", "primary_sym", "alt_one"])]
            internal partial int RequiredWithAlternates(int a);

            [NativeExport("opt_primary", AlternateNames = ["opt_alt"], Optional = true)]
            internal partial int OptionalWithAlternates(int a);
        }
        """;

    [Fact]
    public void ByRefAndNativeUtf8_CompileCleanlyInModernMode()
    {
        var outcome = GeneratorTestHarness.Run(ByRefAndUtf8Source);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();

        generated.Should().Contain("delegate* unmanaged[Cdecl]<int*, void>");
        generated.Should().Contain("delegate* unmanaged[Cdecl]<global::Sample.Point2D*, void>");
        generated.Should().Contain("delegate* unmanaged[Cdecl]<global::Sample.Point2D*, ulong*, int>");
        generated.Should().Contain("delegate* unmanaged[Cdecl]<byte*, byte*, int>");
        generated.Should().Contain("NativeUtf8Input.RentNullTerminated");
        generated.Should().Contain("Unsafe.AsRef(in point)");
        generated.Should().Contain("point = default;");
        generated.Should().Contain("checksum = default;");
    }

    [Fact]
    public void ByRefAndNativeUtf8_CompileCleanlyInFrameworkFallbackModeWithoutUnsafeForSafeSignatures()
    {
        const string safeFrameworkSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [StructLayout(LayoutKind.Sequential)]
            internal struct Pair
            {
                public int A;
                public int B;
            }

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class SafeNetFxApi
            {
                [NativeExport]
                internal partial void Increment(ref int value);

                [NativeExport("get_pair")]
                internal partial void GetPair(out Pair pair);

                [NativeExport("check_pair")]
                internal partial int CheckPair(in Pair pair, out ulong checksum);

                [NativeExport("set_kv")]
                internal partial int SetKeyValue([NativeUtf8] string name, [NativeUtf8] string? value);
            }
            """;

        var outcome = GeneratorTestHarness.RunFrameworkFallbackMode(safeFrameworkSource, allowUnsafe: false);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();
        generated.Should().Contain("private delegate void __NativeDelegate_");
        generated.Should().Contain("byte[]? name, byte[]? value");
        generated.Should().Contain("NativeUtf8Input.GetNullTerminatedByteCount");
        generated.Should().NotContain("delegate* unmanaged");
    }

    [Fact]
    public void SetLastError_EmitsLastSystemErrorCaptureOnModern_AndAttributeFlagOnFramework()
    {
        var modern = GeneratorTestHarness.Run(SetLastErrorSource);
        modern.GeneratorDiagnostics.Should().BeEmpty();
        modern.CompilationErrors.Should().BeEmpty();
        modern.GeneratedSources.Should().HaveCount(2);

        var win32Generated = modern.GeneratedSources
            .Single(s => s.HintName.Contains("Win32Api", StringComparison.Ordinal))
            .SourceText.ToString();
        win32Generated.Should().Contain("Marshal.SetLastSystemError(0);");
        win32Generated.Should().Contain("Marshal.GetLastSystemError();");
        win32Generated.Should().Contain("Marshal.SetLastPInvokeError(");

        // OverriddenNoLastError must not emit SetLastSystemError
        var overriddenIndex = win32Generated.IndexOf("partial int OverriddenNoLastError", StringComparison.Ordinal);
        overriddenIndex.Should().BeGreaterThan(0);
        var overriddenBody = win32Generated.Substring(overriddenIndex);
        overriddenBody.Should().NotContain("SetLastSystemError");

        var framework = GeneratorTestHarness.RunFrameworkFallbackMode(SetLastErrorSource, allowUnsafe: false);
        framework.GeneratorDiagnostics.Should().BeEmpty();
        framework.CompilationErrors.Should().BeEmpty();
        var frameworkWin32 = framework.GeneratedSources
            .Single(s => s.HintName.Contains("Win32Api", StringComparison.Ordinal))
            .SourceText.ToString();
        frameworkWin32.Should().Contain("CallingConvention.StdCall, SetLastError = true)]");
        frameworkWin32.Should().Contain("CallingConvention.StdCall)]");
    }

    [Fact]
    public void DefaultExportNameAndAlternateNames_EmitDeduplicatedTryGetExportFallbackChains()
    {
        var outcome = GeneratorTestHarness.Run(DefaultAndAlternateNamesSource);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();

        generated.Should().Contain("GetRequiredExport(\"exact_symbol\")");
        generated.Should().Contain("TryGetExport(\"primary_sym\", out var __addr_");
        generated.Should().Contain("TryGetExport(\"alt_one\", out __addr_");
        generated.Should().Contain("TryGetExport(\"alt_two\", out __addr_");
        generated.Should().Contain("TryGetExport(\"opt_primary\", out var __addr_");
        generated.Should().Contain("TryGetExport(\"opt_alt\", out __addr_");
    }

    [Fact]
    public void Ati0017_RejectsInvalidAlternateNamesAndInvalidNativeUtf8Usage()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class InvalidExtendedApi
            {
                [NativeExport("ok", AlternateNames = ["", "valid"])]
                internal partial int EmptyAlternate();

                [NativeExport("ok2", AlternateNames = ["bad\0alt"])]
                internal partial int NullCharAlternate();

                [NativeExport("bad_utf8_int")]
                internal partial int Utf8OnInt([NativeUtf8] int value);

                [NativeExport("bad_utf8_ref")]
                internal partial int Utf8OnRefString([NativeUtf8] ref string value);
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        outcome.GeneratorDiagnostics.Should().HaveCount(4);
        outcome.GeneratorDiagnostics.Select(static d => d.Id).Should().AllBe("ATI0017");
        outcome.GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Ati0012_AllowsEquivalentPointerAndByRefOrUtf8Aliases_AndRejectsConflictingAlternateAbi()
    {
        const string equivalentSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class EquivalentAliasApi
            {
                [NativeExport("inc_sym")]
                internal unsafe partial void IncPtr(int* value);

                [NativeExport("inc_sym")]
                internal partial void IncRef(ref int value);

                [NativeExport("str_sym")]
                internal unsafe partial int StrPtr(byte* text);

                [NativeExport("str_sym")]
                internal partial int StrUtf8([NativeUtf8] string? text);
            }
            """;

        var equivalentOutcome = GeneratorTestHarness.Run(equivalentSource);
        equivalentOutcome.GeneratorDiagnostics.Should().BeEmpty();
        equivalentOutcome.CompilationErrors.Should().BeEmpty();

        const string conflictingAltSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class ConflictAltApi
            {
                [NativeExport("primary_a", AlternateNames = ["shared_alt"])]
                internal partial int First(int a);

                [NativeExport("shared_alt")]
                internal partial int Second(long a);
            }
            """;

        var conflictOutcome = GeneratorTestHarness.Run(conflictingAltSource);
        conflictOutcome.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ATI0012");
    }
}
