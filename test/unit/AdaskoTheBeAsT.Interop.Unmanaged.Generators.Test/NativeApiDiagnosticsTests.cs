using System;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

public sealed class NativeApiDiagnosticsTests
{
    private const string ValidPrimitivesAndStructsSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;
        using Word = System.UInt32;
        using NativeHandle = System.IntPtr;

        namespace Sample;

        internal enum NativeMode : byte
        {
            Default = 0,
            Strict = 1,
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SeqHeader
        {
            public byte Tag;
            public int Count;
            public nuint Length;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct ExplicitUnion
        {
            [FieldOffset(0)]
            public uint AsUInt32;

            [FieldOffset(0)]
            public float AsSingle;
        }

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class ValidApi
        {
            [NativeExport("all_primitives")]
            internal partial double CallPrimitives(
                sbyte a,
                byte b,
                short c,
                ushort d,
                int e,
                Word f,
                long g,
                ulong h,
                float i,
                double j,
                NativeHandle k,
                nuint l,
                NativeMode m);

            [NativeExport("with_pointers")]
            internal unsafe partial void* CallPointers(
                void* opaque,
                byte* data,
                int** matrix,
                SeqHeader* header,
                ExplicitUnion unionValue,
                delegate* unmanaged[Cdecl]<int, int> callback);

            [NativeExport("with_library_structs")]
            internal partial int CallLibraryStructs(NativeCallbackToken token);
        }
        """;

    private const string ConditionalAndEscapedSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        [NativeApi(CallingConvention.Cdecl)]
        public sealed partial class GlobalApi
        {
            [NativeExport("global_add")]
            public partial int Add(int @in, int @event);

        #if ENABLE_OPTIONAL
            [NativeExport("global_opt", Optional = true)]
            public partial void Reset();
        #endif
        }

        namespace @internal.interop
        {
            [NativeApi(CallingConvention.Cdecl)]
            public sealed partial class @event
            {
                public int Tag { get; }

                public @event(UnmanagedLibrary library, int tag)
                    : this(library)
                {
                    Tag = tag;
                }

                [NativeExport("kw_call")]
                public partial int @lock(int @params);
            }

            [NativeApi(CallingConvention.Cdecl)]
            public sealed partial class CustomCtorApi
            {
                public CustomCtorApi(UnmanagedLibrary library)
                {
                    InitializeNativeExports(library);
                }

                [NativeExport("custom_fn")]
                public partial int Invoke(int value);
            }
        }
        """;

    private const string NestedManagedStructFailingSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [StructLayout(LayoutKind.Sequential)]
        internal struct InnerManaged
        {
            public int Code;
            public string? Name;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct OuterWrapper
        {
            public InnerManaged Inner;
        }

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class ManagedFieldApi
        {
            [NativeExport("managed_struct_fn")]
            internal partial int Submit(OuterWrapper payload);
        }
        """;

    private const string NestedUnmanagedStructValidSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample;

        [StructLayout(LayoutKind.Sequential)]
        internal struct InnerNative
        {
            public int Code;
            public NativeCallbackToken Token;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct OuterNative
        {
            public InnerNative Inner;
        }

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class NativeFieldApi
        {
            [NativeExport("native_struct_fn")]
            internal partial int Submit(OuterNative payload);
        }
        """;

    [Theory]
    [InlineData("char value", "char")]
    [InlineData("decimal value", "decimal")]
    [InlineData("int? value", "int?")]
    [InlineData("object value", "object")]
    [InlineData("System.Span<byte> value", "Span<byte>")]
    [InlineData("System.ReadOnlySpan<byte> value", "ReadOnlySpan<byte>")]
    [InlineData("ref char value", "char")]
    [InlineData("out decimal value", "decimal")]
    [InlineData("in object value", "object")]
    [InlineData("unsafe char* value", "char")]
    [InlineData("unsafe delegate*<int, int> value", "delegate*<int, int>")]
    public void Ati0001_RejectsUnsupportedRawAbiTypesWithoutDuplicates(
        string parameterDeclaration,
        string expectedMessageFragment)
    {
        var methodModifier = parameterDeclaration.StartsWith("unsafe ", StringComparison.Ordinal)
            ? "internal unsafe partial"
            : "internal partial";
        var paramDecl = parameterDeclaration.StartsWith("unsafe ", StringComparison.Ordinal)
            ? parameterDeclaration.Substring("unsafe ".Length)
            : parameterDeclaration;

        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class BadApi
            {
                [NativeExport("bad_fn")]
                {{methodModifier}} int Call({{paramDecl}});
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0001");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("bad_fn").And.Contain(expectedMessageFragment);
        diag.Location.Should().NotBe(Location.None);
        diag.Location.GetLineSpan().Path.Should().Be("TestApi.cs");
        diag.Location.GetLineSpan().StartLinePosition.Line.Should().Be(9);
        diag.Location.SourceSpan.Length.Should().BeGreaterThan(0);
        outcome.GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void Ati0001_RejectsVarargsAndRefReturns()
    {
        const string varargSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class VarargApi
            {
                [NativeExport("vararg_fn")]
                internal partial int Call(int count, __arglist);
            }
            """;

        var varargOutcome = GeneratorTestHarness.Run(varargSource);
        var varargDiag = varargOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        varargDiag.Id.Should().Be("ATI0001");
        varargDiag.GetMessage().Should().Contain("__arglist");

        const string refReturnSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class RefReturnApi
            {
                [NativeExport("ref_ret_fn")]
                internal partial ref int Call();
            }
            """;

        var refReturnOutcome = GeneratorTestHarness.Run(refReturnSource);
        var refReturnDiag = refReturnOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        refReturnDiag.Id.Should().Be("ATI0001");
        refReturnDiag.GetMessage().Should().Contain("ref int");
    }

    [Fact]
    public void Ati0001_ValidCounterpart_AcceptsAllSupportedRawPrimitivesPointersEnumsAndStructs()
    {
        var outcome = GeneratorTestHarness.Run(ValidPrimitivesAndStructsSource);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        outcome.GeneratedSources.Should().ContainSingle();
    }

    [Theory]
    [InlineData("[NativeApi]", "[NativeExport(\"fn\")]", "none specified")]
    [InlineData("[NativeApi(CallingConvention.Winapi)]", "[NativeExport(\"fn\")]", "CallingConvention.Winapi")]
    [InlineData("[NativeApi(CallingConvention.Cdecl)]", "[NativeExport(\"fn\", CallingConvention = CallingConvention.FastCall)]", "CallingConvention.FastCall")]
    public void Ati0002_RejectsMissingOrUnsupportedCallingConvention(
        string apiAttribute,
        string exportAttribute,
        string expectedReason)
    {
        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            {{apiAttribute}}
            internal sealed partial class BadConvApi
            {
                {{exportAttribute}}
                internal partial int Call(int value);
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0002");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("fn").And.Contain(expectedReason);
        diag.Location.GetLineSpan().StartLinePosition.Line.Should().Be(9);
    }

    [Fact]
    public void Ati0002_ValidCounterpart_SupportsInheritedOverriddenAndPerMethodConventions()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class InheritedApi
            {
                [NativeExport("cdecl_fn")]
                internal partial int CdeclCall(int a);

                [NativeExport("stdcall_fn", CallingConvention = CallingConvention.StdCall)]
                internal partial int StdcallOverride(int a);
            }

            [NativeApi]
            internal sealed partial class PerMethodApi
            {
                [NativeExport("m_cdecl", CallingConvention = CallingConvention.Cdecl)]
                internal partial void First();

                [NativeExport("m_stdcall", CallingConvention = CallingConvention.StdCall)]
                internal partial void Second();
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        outcome.GeneratedSources.Should().HaveCount(2);
        var inheritedSource = outcome.GeneratedSources
            .Single(s => s.HintName.Contains("InheritedApi", StringComparison.Ordinal))
            .SourceText.ToString();
        inheritedSource.Should().Contain("delegate* unmanaged[Cdecl]<int, int>");
        inheritedSource.Should().Contain("delegate* unmanaged[Stdcall]<int, int>");
    }

    [Theory]
    [InlineData("internal partial bool Check(int a);")]
    [InlineData("internal partial int Check(bool flag);")]
    [InlineData("internal partial int Check(BoolAlias flag);")]
    [InlineData("internal unsafe partial int Check(bool* flagPtr);")]
    [InlineData("internal partial int Check(StructWithBool value);")]
    public void Ati0003_RejectsImplicitBooleanRepresentation(string methodDeclaration)
    {
        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using BoolAlias = System.Boolean;

            namespace Sample;

            [StructLayout(LayoutKind.Sequential)]
            internal struct StructWithBool
            {
                public bool Active;
            }

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class BoolApi
            {
                [NativeExport("bool_fn")]
                {{methodDeclaration}}
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0003");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("bool_fn");
        diag.Location.GetLineSpan().StartLinePosition.Line.Should().Be(16);
    }

    [Fact]
    public void Ati0004_RejectsNestedManagedFieldsInRawStruct_AndValidCounterpartPasses()
    {
        var failingOutcome = GeneratorTestHarness.Run(NestedManagedStructFailingSource);
        var diag = failingOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0004");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("managed_struct_fn").And.Contain("InnerManaged").And.Contain("Name");
        diag.Location.GetLineSpan().StartLinePosition.Line.Should().Be(22);

        var validOutcome = GeneratorTestHarness.Run(NestedUnmanagedStructValidSource);
        validOutcome.GeneratorDiagnostics.Should().BeEmpty();
        validOutcome.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[StructLayout(LayoutKind.Auto)] internal struct BadStruct { public int A; }", "BadStruct", "LayoutKind.Auto")]
    [InlineData("internal struct UnannotatedStruct { public int A; }", "UnannotatedStruct", "missing explicit")]
    [InlineData("[StructLayout(LayoutKind.Sequential)] internal struct EmptyStruct { }", "EmptyStruct", "empty struct")]
    [InlineData("[StructLayout(LayoutKind.Sequential)] internal struct GenericStruct<T> where T : unmanaged { public T Value; }", "GenericStruct<int>", "generic struct")]
    [InlineData("[StructLayout(LayoutKind.Sequential)] internal ref struct RefStruct { public int A; }", "RefStruct", "ref struct")]
    public void Ati0005_RejectsUnsupportedOrAutomaticNativeLayout(
        string structDeclaration,
        string paramType,
        string expectedReason)
    {
        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            {{structDeclaration}}

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class LayoutApi
            {
                [NativeExport("layout_fn")]
                internal partial int Submit({{paramType}} payload);
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0005");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("layout_fn").And.Contain(expectedReason);
    }

    [Fact]
    public void Ati0005_RejectsDisallowedBclAutoLayoutStructAndRefStructView()
    {
        const string failingSource = """
            using System;
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class BclLayoutApi
            {
                [NativeExport("dt_fn")]
                internal partial int Submit(DateTime timestamp);
            }
            """;

        var failingOutcome = GeneratorTestHarness.Run(failingSource);
        failingOutcome.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ATI0005");

        const string refStructSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class RefStructViewApi
            {
                [NativeExport("utf8_fn")]
                internal partial int Submit(NativeUtf8View text);
            }
            """;

        var refStructOutcome = GeneratorTestHarness.Run(refStructSource);
        refStructOutcome.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ATI0005");
    }

    [Fact]
    public void Ati0005_ValidatesExternalMetadataStructLayouts()
    {
        var externalRef = GeneratorTestHarness.CompileExternalAssembly(
            "ExternalNativeTypes",
            """
            using System.Runtime.InteropServices;

            namespace ExternalNative;

            [StructLayout(LayoutKind.Sequential)]
            public struct WireHeader
            {
                public uint Magic;
                public ulong Length;
            }

            [StructLayout(LayoutKind.Auto)]
            public struct ExternalAutoStruct
            {
                public uint Magic;
                public ulong Length;
            }
            """);

        const string validSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using ExternalNative;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class ExternalStructApi
            {
                [NativeExport("wire_fn")]
                internal partial int Submit(WireHeader header);
            }
            """;

        var validOutcome = GeneratorTestHarness.Run(validSource, extraReferences: [externalRef]);
        validOutcome.GeneratorDiagnostics.Should().BeEmpty();
        validOutcome.CompilationErrors.Should().BeEmpty();

        const string externalAutoSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using ExternalNative;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class ExternalAutoApi
            {
                [NativeExport("auto_fn")]
                internal partial int Submit(ExternalAutoStruct header);
            }
            """;

        var externalAutoOutcome = GeneratorTestHarness.Run(externalAutoSource, extraReferences: [externalRef]);
        externalAutoOutcome.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ATI0005");
    }

    [Fact]
    public void Ati0012_RejectsConflictingDuplicateExportsAcrossPartialFiles_AndAllowsMatchingAliasExports()
    {
        const string part1 = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class ConflictApi
            {
                [NativeExport("shared_sym")]
                internal partial int First(int a, int b);
            }
            """;

        const string part2 = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            internal sealed partial class ConflictApi
            {
                [NativeExport("shared_sym", CallingConvention = CallingConvention.StdCall)]
                internal partial int Second(int a, int b);
            }
            """;

        var conflictOutcome = GeneratorTestHarness.RunMultiple([("Part1.cs", part1), ("Part2.cs", part2)]);
        var diag = conflictOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0012");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("shared_sym").And.Contain("ConflictApi");

        const string matchingSource = """
            using System;
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using NativePtr = System.IntPtr;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class MatchingAliasApi
            {
                [NativeExport("shared_sym")]
                internal partial int Primary(nint handle);

                [NativeExport("shared_sym")]
                internal partial int Secondary(NativePtr handle);
            }
            """;

        var matchingOutcome = GeneratorTestHarness.Run(matchingSource);
        matchingOutcome.GeneratorDiagnostics.Should().BeEmpty();
        matchingOutcome.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("internal partial int Call(string text);")]
    [InlineData("internal partial int Call(string? text);")]
    [InlineData("internal partial int Call(StrAlias text);")]
    [InlineData("internal partial int Call(System.Text.StringBuilder buffer);")]
    [InlineData("internal partial int Call(byte[] buffer);")]
    [InlineData("internal partial int Call(System.Action callback);")]
    [InlineData("internal partial int Call(SafeLibraryHandle handle);")]
    [InlineData("internal partial int Call([MarshalAs(UnmanagedType.I1)] byte flag);")]
    [InlineData("[return: MarshalAs(UnmanagedType.I4)] internal partial int Call(int value);")]
    [InlineData("internal partial int Call([In] int value);")]
    [InlineData("internal partial int Call(StructWithMarshalAs value);")]
    public void Ati0015_RejectsAutomaticMarshallingRequests(string methodDeclaration)
    {
        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using StrAlias = System.String;

            namespace Sample;

            [StructLayout(LayoutKind.Sequential)]
            internal struct StructWithMarshalAs
            {
                [MarshalAs(UnmanagedType.I1)]
                public byte Flag;
            }

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class MarshallingApi
            {
                [NativeExport("marshal_fn")]
                {{methodDeclaration}}
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0015");
        diag.Severity.Should().Be(DiagnosticSeverity.Error);
        diag.GetMessage().Should().Contain("marshal_fn");
    }

    [Theory]
    [InlineData("internal partial class NotSealedApi { }", "sealed")]
    [InlineData("internal sealed class NotPartialApi { }", "partial")]
    [InlineData("internal static partial class StaticApi { }", "non-static")]
    [InlineData("internal abstract partial class AbstractApi { }", "non-abstract")]
    [InlineData("internal sealed partial class GenericApi<T> { }", "generic")]
    [InlineData("file sealed partial class FileScopedApi { }", "file-scoped")]
    public void Ati0016_RejectsInvalidNativeApiTypeDeclarations(
        string classDeclaration,
        string expectedReason)
    {
        var source = $$"""
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            {{classDeclaration}}
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0016");
        diag.GetMessage().Should().Contain(expectedReason);
    }

    [Fact]
    public void Ati0016_RejectsNestedNativeApiClass()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            internal sealed partial class Outer
            {
                [NativeApi(CallingConvention.Cdecl)]
                internal sealed partial class NestedApi
                {
                    [NativeExport("fn")]
                    internal partial int Call();
                }
            }
            """;

        var outcome = GeneratorTestHarness.Run(source);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0016");
        diag.GetMessage().Should().Contain("nested");
    }

    [Fact]
    public void Ati0017_RejectsOrphanStaticGenericAndEmptyExportDeclarations()
    {
        const string orphanSource = """
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            internal sealed partial class MissingApiAttribute
            {
                [NativeExport("orphan_fn")]
                internal partial int Call();
            }
            """;

        var orphanOutcome = GeneratorTestHarness.Run(orphanSource);
        orphanOutcome.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ATI0017");

        const string invalidExportsSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class InvalidMethodsApi
            {
                [NativeExport("static_fn")]
                internal static partial int StaticCall();

                [NativeExport("generic_fn")]
                internal partial int GenericCall<T>(int a);

                [NativeExport("body_fn")]
                internal int BodyCall() => 0;

                [NativeExport("")]
                internal partial int EmptyName();
            }
            """;

        var invalidOutcome = GeneratorTestHarness.Run(invalidExportsSource);
        invalidOutcome.GeneratorDiagnostics.Should().HaveCount(4);
        invalidOutcome.GeneratorDiagnostics.Select(static d => d.Id).Should().AllBe("ATI0017");
    }

    [Fact]
    public void Ati0018_RejectsOptionalCapabilityPropertyCollisions()
    {
        const string userCollisionSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class CollisionApi
            {
                internal bool HasReset => true;

                [NativeExport("reset", Optional = true)]
                internal partial void Reset();
            }
            """;

        var userCollisionOutcome = GeneratorTestHarness.Run(userCollisionSource);
        var userDiag = userCollisionOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        userDiag.Id.Should().Be("ATI0018");
        userDiag.GetMessage().Should().Contain("HasReset");

        const string overloadCollisionSource = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class OverloadCollisionApi
            {
                [NativeExport("reset_a", Optional = true)]
                internal partial void Reset(int a);

                [NativeExport("reset_b", Optional = true)]
                internal partial void Reset(int a, int b);
            }
            """;

        var overloadOutcome = GeneratorTestHarness.Run(overloadCollisionSource);
        var overloadDiag = overloadOutcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        overloadDiag.Id.Should().Be("ATI0018");
        overloadDiag.GetMessage().Should().Contain("HasReset");
    }

    [Fact]
    public void Ati0019_RejectsMissingAllowUnsafeBlocksForModernFunctionPointers()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class SafeProjectApi
            {
                [NativeExport("probe_version")]
                internal partial int Version();
            }
            """;

        var outcome = GeneratorTestHarness.Run(source, allowUnsafe: false);

        var diag = outcome.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diag.Id.Should().Be("ATI0019");
        diag.GetMessage().Should().Contain("AllowUnsafeBlocks");
        outcome.GeneratedSources.Should().BeEmpty();
    }

    [Fact]
    public void ConditionalCompilation_NullableDisable_GlobalNamespace_EscapedIdentifiers_AndCustomConstructors_CompileCleanly()
    {
        var withOptional = GeneratorTestHarness.Run(
            ConditionalAndEscapedSource,
            nullableContextOptions: NullableContextOptions.Disable,
            preprocessorSymbols: ["ENABLE_OPTIONAL"]);
        withOptional.GeneratorDiagnostics.Should().BeEmpty();
        withOptional.CompilationErrors.Should().BeEmpty();
        withOptional.GeneratedSources.Should().HaveCount(3);
        withOptional.GeneratedSources
            .Single(s => string.Equals(s.HintName, "Global.GlobalApi.NativeApi.g.cs", StringComparison.Ordinal))
            .SourceText.ToString()
            .Should().Contain("public bool HasReset");

        var withoutOptional = GeneratorTestHarness.Run(
            ConditionalAndEscapedSource,
            nullableContextOptions: NullableContextOptions.Enable);
        withoutOptional.GeneratorDiagnostics.Should().BeEmpty();
        withoutOptional.CompilationErrors.Should().BeEmpty();
        withoutOptional.GeneratedSources
            .Single(s => string.Equals(s.HintName, "Global.GlobalApi.NativeApi.g.cs", StringComparison.Ordinal))
            .SourceText.ToString()
            .Should().NotContain("HasReset");
    }

    [Fact]
    public void FrameworkFallbackMode_GeneratesConcreteUnmanagedFunctionPointerDelegatesWithoutUnsafe()
    {
        const string source = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class NetFxApi
            {
                [NativeExport("add_fn")]
                internal partial int Add(int a, int b);

                [NativeExport("opt_fn", Optional = true)]
                internal partial void OptionalReset();
            }
            """;

        var outcome = GeneratorTestHarness.RunFrameworkFallbackMode(source, allowUnsafe: false);

        outcome.GeneratorDiagnostics.Should().BeEmpty();
        outcome.CompilationErrors.Should().BeEmpty();
        var generated = outcome.GeneratedSources.Should().ContainSingle().Subject.SourceText.ToString();
        generated.Should().Contain("UnmanagedFunctionPointer");
        generated.Should().Contain("Marshal.GetDelegateForFunctionPointer");
        generated.Should().NotContain("delegate* unmanaged");
    }
}
