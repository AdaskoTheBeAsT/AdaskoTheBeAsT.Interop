using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

public class GeneratorInternalTypesTests
{
    [Fact]
    public void EquatableArray_CoversEqualityAndHashing()
    {
        var defaultArray = default(EquatableArray<string>);
        var emptyArray = EquatableArray<string>.Empty;
        var fromDefaultImmutable = new EquatableArray<string>(default);
        var alpha = new EquatableArray<string>(["a", "b"]);
        var alphaCopy = new EquatableArray<string>(["a", "b"]);
        var beta = new EquatableArray<string>(["a", "c"]);
        var shorter = new EquatableArray<string>(["a"]);

        defaultArray.Length.Should().Be(0);
        defaultArray.IsEmpty.Should().BeTrue();
        emptyArray.IsEmpty.Should().BeTrue();
        fromDefaultImmutable.IsEmpty.Should().BeTrue();
        alpha.Length.Should().Be(2);
        alpha.IsEmpty.Should().BeFalse();
        alpha[0].Should().Be("a");
        alpha[1].Should().Be("b");

        (defaultArray == emptyArray).Should().BeTrue();
        (defaultArray != emptyArray).Should().BeFalse();
        (alpha == alphaCopy).Should().BeTrue();
        (alpha != beta).Should().BeTrue();
        alpha.Equals(shorter).Should().BeFalse();
        alpha.Equals(beta).Should().BeFalse();
        alpha.Equals((object)alphaCopy).Should().BeTrue();
        alpha.Equals((object)"not-an-array").Should().BeFalse();
        alpha.Equals(obj: null).Should().BeFalse();

        alpha.GetHashCode().Should().Be(alphaCopy.GetHashCode());
        defaultArray.GetHashCode().Should().Be(emptyArray.GetHashCode());
    }

    [Fact]
    public void EquatableArray_CoversStructGenericAndNonGenericEnumerators()
    {
        var alpha = new EquatableArray<string>(["a", "b"]);
        var defaultArray = default(EquatableArray<string>);

        var viaStructEnum = new Queue<string>();
        foreach (var item in alpha)
        {
            viaStructEnum.Enqueue(item);
        }

        viaStructEnum.Should().Equal("a", "b");

        var viaGenericEnum = new Queue<string>();
        foreach (var item in (IEnumerable<string>)alpha)
        {
            viaGenericEnum.Enqueue(item);
        }

        viaGenericEnum.Should().Equal("a", "b");

        var viaNonGenericEnum = new Queue<object?>();
        foreach (var item in (IEnumerable)alpha)
        {
            viaNonGenericEnum.Enqueue(item);
        }

        viaNonGenericEnum.Should().Equal("a", "b");

        var emptyItems = new Queue<string>();
        foreach (var item in defaultArray)
        {
            emptyItems.Enqueue(item);
        }

        emptyItems.Should().BeEmpty();
    }

    [Fact]
    public void LocationInfo_EqualityAndConversionHandleNoneAndValidSpans()
    {
        var none = LocationInfo.FromLocation(location: null);
        none.ToLocation().Should().Be(Location.None);

        var loc1 = new LocationInfo(
            "Test.cs",
            new TextSpan(10, 5),
            new LinePositionSpan(new LinePosition(1, 2), new LinePosition(1, 7)));
        var loc2 = new LocationInfo(
            "Test.cs",
            new TextSpan(10, 5),
            new LinePositionSpan(new LinePosition(1, 2), new LinePosition(1, 7)));
        var loc3 = new LocationInfo(
            "Other.cs",
            new TextSpan(10, 5),
            new LinePositionSpan(new LinePosition(1, 2), new LinePosition(1, 7)));

        loc1.Equals(loc2).Should().BeTrue();
        loc1.Equals(loc3).Should().BeFalse();
        loc1.Equals((object)loc2).Should().BeTrue();
        loc1.GetHashCode().Should().Be(loc2.GetHashCode());

        var roslynLocation = loc1.ToLocation();
        roslynLocation.GetLineSpan().Path.Should().Be("Test.cs");
        roslynLocation.SourceSpan.Should().Be(new TextSpan(10, 5));
        loc1.Equals(other: null).Should().BeFalse();
    }

    [Fact]
    public void MetadataStructLayoutInspector_AllowsNestedSequentialAndExplicitExternalStructs()
    {
        var externalRef = CreateExternalNestedLayoutAssembly();
        const string validConsumer = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using ExternalLayouts;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class NestedValidApi
            {
                [NativeExport("use_seq")]
                internal partial int UseSequential(OuterContainer.NestedSequential value);

                [NativeExport("use_exp")]
                internal partial int UseExplicit(OuterContainer.NestedExplicit value);
            }
            """;

        var validOutcome = GeneratorTestHarness.RunMultiple(
            [("NestedValidApi.cs", validConsumer)],
            extraReferences: [externalRef]);
        validOutcome.GeneratorDiagnostics.Should().BeEmpty();
        validOutcome.CompilationErrors.Should().BeEmpty();
        validOutcome.GeneratedSources.Should().ContainSingle();
    }

    [Fact]
    public void MetadataStructLayoutInspector_RejectsNestedAutoExternalStruct()
    {
        var externalRef = CreateExternalNestedLayoutAssembly();
        const string invalidAutoConsumer = """
            using System.Runtime.InteropServices;
            using AdaskoTheBeAsT.Interop.Unmanaged;
            using ExternalLayouts;

            namespace Sample;

            [NativeApi(CallingConvention.Cdecl)]
            internal sealed partial class NestedInvalidApi
            {
                [NativeExport("use_auto")]
                internal partial int UseAuto(OuterContainer.NestedAuto value);
            }
            """;

        var invalidOutcome = GeneratorTestHarness.RunMultiple(
            [("NestedInvalidApi.cs", invalidAutoConsumer)],
            extraReferences: [externalRef]);
        invalidOutcome.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "ATI0005");
        invalidOutcome.GeneratedSources.Should().BeEmpty();
    }

    private static MetadataReference CreateExternalNestedLayoutAssembly()
    {
        const string externalSource = """
            using System.Runtime.InteropServices;

            namespace ExternalLayouts
            {
                public static class OuterContainer
                {
                    [StructLayout(LayoutKind.Sequential)]
                    public struct NestedSequential
                    {
                        public int Value;
                    }

                    [StructLayout(LayoutKind.Explicit)]
                    public struct NestedExplicit
                    {
                        [FieldOffset(0)]
                        public int AsInt;

                        [FieldOffset(0)]
                        public float AsFloat;
                    }

                    [StructLayout(LayoutKind.Auto)]
                    public struct NestedAuto
                    {
                        public int First;
                        public long Second;
                    }
                }
            }
            """;

        return GeneratorTestHarness.CompileExternalAssembly("ExternalLayoutsAssembly", externalSource);
    }
}
