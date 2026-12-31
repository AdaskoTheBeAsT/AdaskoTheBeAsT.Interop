using System;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

public sealed class NativeApiIncrementalCachingTests
{
    private const string PartASource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample.Deterministic;

        [NativeApi(CallingConvention.Cdecl)]
        public sealed partial class ProbeApi
        {
            [NativeExport("probe_zeta")]
            public partial int Zeta(int x);

            [NativeExport("probe_alpha", Optional = true)]
            public partial void Alpha();
        }
        """;

    private const string PartBSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample.Deterministic;

        public sealed partial class ProbeApi
        {
            [NativeExport("probe_middle", CallingConvention = CallingConvention.StdCall)]
            public partial long Middle(nint ptr, nuint count);
        }
        """;

    private const string ApiAInitialSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample.Incremental;

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class ApiA
        {
            [NativeExport("api_a_v1")]
            internal partial int Run(int x);
        }
        """;

    private const string ApiAEditedSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample.Incremental;

        [NativeApi(CallingConvention.Cdecl)]
        internal sealed partial class ApiA
        {
            [NativeExport("api_a_v2")]
            internal partial int Run(int x);
        }
        """;

    private const string ApiBSource = """
        using System.Runtime.InteropServices;
        using AdaskoTheBeAsT.Interop.Unmanaged;

        namespace Sample.Incremental;

        [NativeApi(CallingConvention.StdCall)]
        internal sealed partial class ApiB
        {
            [NativeExport("api_b_stable")]
            internal partial int Compute(int a, int b);
        }
        """;

    [Fact]
    public void GenerationIsDeterministicAcrossPartialFileOrder()
    {
        var first = GeneratorTestHarness.RunMultiple([("PartA.cs", PartASource), ("PartB.cs", PartBSource)]);
        var second = GeneratorTestHarness.RunMultiple([("PartB.cs", PartBSource), ("PartA.cs", PartASource)]);

        first.GeneratorDiagnostics.Should().BeEmpty();
        first.CompilationErrors.Should().BeEmpty();
        second.GeneratorDiagnostics.Should().BeEmpty();
        second.CompilationErrors.Should().BeEmpty();

        var firstFile = first.GeneratedSources.Should().ContainSingle().Subject;
        var secondFile = second.GeneratedSources.Should().ContainSingle().Subject;

        firstFile.HintName.Should().Be(secondFile.HintName);
        firstFile.SourceText.ToString().Should().Be(secondFile.SourceText.ToString());
        firstFile.SourceText.ToString().Should().NotContain("\r\n");
    }

    [Fact]
    public void EditingOneApiLeavesUnaffectedApiCachedInIncrementalPipeline()
    {
        var firstOutcome = GeneratorTestHarness.RunMultiple([("ApiA.cs", ApiAInitialSource), ("ApiB.cs", ApiBSource)]);
        firstOutcome.GeneratorDiagnostics.Should().BeEmpty();
        firstOutcome.CompilationErrors.Should().BeEmpty();
        firstOutcome.GeneratedSources.Should().HaveCount(2);

        var ct = TestContext.Current.CancellationToken;
        var originalTreeA = firstOutcome.InputCompilation.SyntaxTrees
            .Single(t => string.Equals(t.FilePath, "ApiA.cs", StringComparison.Ordinal));
        var updatedTreeA = CSharpSyntaxTree.ParseText(
            ApiAEditedSource,
            (CSharpParseOptions)originalTreeA.Options,
            path: "ApiA.cs",
            cancellationToken: ct);
        var secondCompilation = firstOutcome.InputCompilation.ReplaceSyntaxTree(originalTreeA, updatedTreeA);

        var secondDriver = firstOutcome.Driver.RunGenerators(secondCompilation, ct);
        var secondResult = secondDriver.GetRunResult().Results.Single();

        secondResult.Diagnostics.Should().BeEmpty();
        secondResult.GeneratedSources.Should().HaveCount(2);

        var outputsByType = secondResult.TrackedSteps["NativeApiModels"]
            .SelectMany(static step => step.Outputs)
            .ToArray();

        outputsByType.Should().Contain(
            o => o.Reason == IncrementalStepRunReason.Cached || o.Reason == IncrementalStepRunReason.Unchanged);
        outputsByType.Should().Contain(o => o.Reason == IncrementalStepRunReason.Modified);

        var sourceOutputs = secondResult.TrackedOutputSteps
            .SelectMany(static pair => pair.Value)
            .SelectMany(static step => step.Outputs)
            .ToArray();

        sourceOutputs.Should().Contain(o => o.Reason == IncrementalStepRunReason.Cached);
        sourceOutputs.Should().Contain(o => o.Reason == IncrementalStepRunReason.Modified);
    }
}
