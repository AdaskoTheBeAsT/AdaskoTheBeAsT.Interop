using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

public class PeImageEditorV6Tests
{
    [Fact]
    public void V1DelayImports_ParsesImageBaseNamedAndOrdinalSymbolsAndRewritesModuleNameIdempotently()
    {
        const uint customImageBase = 0x10000000u;
        var bytes = SyntheticPeBuilder.BuildWithDelayImports(
            [
                new SyntheticImportDescriptorSpec(
                    "delayold.dll",
                    [(0x0012, "DelayAlpha", 0), (0, null, 42)]),
            ],
            attributes: 0u,
            isPe32Plus: false,
            imageBase32: customImageBase);

        var header = PeHeaderParser.Parse(bytes, "v1delay.dll", new PeImageValidationOptions());
        header.ImageBase.Should().Be(customImageBase);

        var editor = PeImageEditor.FromBytes(bytes, "v1delay.dll");
        editor.GetDelayImportedModuleNames().Should().Equal("delayold.dll");

        var symbols = editor.GetDelayImportedSymbols();
        symbols.Should().HaveCount(2);
        symbols[0].ModuleName.Should().Be("delayold.dll");
        symbols[0].SymbolName.Should().Be("DelayAlpha");
        symbols[0].Hint.Should().Be(0x0012);
        symbols[0].IsOrdinal.Should().BeFalse();
        symbols[0].IsDelayImport.Should().BeTrue();
        symbols[0].DescriptorIndex.Should().Be(0);

        symbols[1].ModuleName.Should().Be("delayold.dll");
        symbols[1].SymbolName.Should().BeNull();
        symbols[1].Ordinal.Should().Be(42);
        symbols[1].IsOrdinal.Should().BeTrue();
        symbols[1].IsDelayImport.Should().BeTrue();

        editor.RewriteDelayImportModuleName("delayold.dll", "dly0.dll");
        editor.RewriteDelayImportModuleName("delayold.dll", "dly0.dll");
        editor.GetDelayImportedModuleNames().Should().Equal("dly0.dll");

        var reparsed = PeImageEditor.FromBytes(editor.ToArray(), "v1delay_reparsed.dll");
        reparsed.GetDelayImportedModuleNames().Should().Equal("dly0.dll");
        reparsed.GetDelayImportedSymbols().Should().HaveCount(2);
    }

    [Fact]
    public void V1DelayImports_FailClosedOnUnknownAttributesPe32PlusOrOutOfRangeVa()
    {
        var unknownAttrBytes = SyntheticPeBuilder.BuildWithDelayImports(
            [new SyntheticImportDescriptorSpec("d.dll", [(0, "Foo", 0)])],
            attributes: 2u,
            isPe32Plus: false);
        Action parseUnknownAttr = () => _ = PeImageEditor.FromBytes(unknownAttrBytes, "bad_attr.dll");
        parseUnknownAttr.Should().Throw<BadImageFormatException>();

        var pe32PlusV1Bytes = SyntheticPeBuilder.BuildWithDelayImports(
            [new SyntheticImportDescriptorSpec("d.dll", [(0, "Foo", 0)])],
            attributes: 0u,
            isPe32Plus: true);
        Action parsePe32PlusV1 = () => _ = PeImageEditor.FromBytes(pe32PlusV1Bytes, "pe64_v1.dll");
        parsePe32PlusV1.Should().Throw<BadImageFormatException>();

        var outOfRangeVaBytes = SyntheticPeBuilder.BuildWithDelayImports(
            [new SyntheticImportDescriptorSpec("d.dll", [(0, "Foo", 0)])],
            attributes: 0u,
            isPe32Plus: false,
            imageBase32: 0x10000000u,
            overrideBadDllNameValue: 0x05000000u);
        Action parseBadVa = () => _ = PeImageEditor.FromBytes(outOfRangeVaBytes, "bad_va.dll");
        parseBadVa.Should().Throw<BadImageFormatException>();
    }

    [Fact]
    public void DuplicateDescriptorsSymbolCollapseAndExpectedHint_WorkIdempotentlyAndFailClosedByDefault()
    {
        var bytes = BuildDelphiStyleImportPe();
        var editor = PeImageEditor.FromBytes(bytes, "delphi_style.dll");
        editor.GetImportedSymbols().Should().HaveCount(5);

        Action strictDupDesc = () => editor.RewriteImportSymbol("user32.dll", "FindWindowA", "IsWindow");
        strictDupDesc.Should().Throw<BadImageFormatException>();

        Action strictDupTarget = () => editor.RewriteImportSymbol(
            new PeImportSymbolRewrite("user32.dll", "FindWindowA", "IsWindow")
            {
                AllowDuplicateModuleDescriptors = true,
            });
        strictDupTarget.Should().Throw<BadImageFormatException>();

        Action wrongHint = () => editor.RewriteImportSymbol(
            new PeImportSymbolRewrite("user32.dll", "FindWindowA", "IsWindow")
            {
                AllowDuplicateModuleDescriptors = true,
                AllowDuplicateTargetSymbol = true,
                ExpectedHint = 0x9999,
            });
        wrongHint.Should().Throw<BadImageFormatException>();

        var collapseRewrite = new PeImportSymbolRewrite("user32.dll", "FindWindowA", "IsWindow")
        {
            AllowDuplicateModuleDescriptors = true,
            AllowDuplicateTargetSymbol = true,
            ExpectedHint = 0x0202,
        };
        editor.RewriteImportSymbol(collapseRewrite);
        editor.RewriteImportSymbol(collapseRewrite);

        var reparsed = PeImageEditor.FromBytes(editor.ToArray(), "delphi_style_sym.dll");
        var imported = reparsed.GetImportedSymbols();
        imported.Count(s =>
                string.Equals(s.ModuleName, "user32.dll", StringComparison.OrdinalIgnoreCase)
                && string.Equals(s.SymbolName, "IsWindow", StringComparison.Ordinal))
            .Should()
            .Be(2);
    }

    [Fact]
    public void PeImportModuleRewrite_SupportsCollapsingIntoExistingTargetAndDuplicateDescriptors()
    {
        var bytes = BuildDelphiStyleImportPe();
        var editor = PeImageEditor.FromBytes(bytes, "delphi_style.dll");

        Action strictModuleCollapse = () => editor.RewriteImportModuleName("olepro32.dll", "oleaut32.dll");
        strictModuleCollapse.Should().Throw<BadImageFormatException>();

        var moduleCollapse = new PeImportModuleRewrite("olepro32.dll", "oleaut32.dll")
        {
            AllowExistingTargetModule = true,
        };
        editor.RewriteImportModuleName(moduleCollapse);
        editor.RewriteImportModuleName(moduleCollapse);

        var dupModuleRename = new PeImportModuleRewrite("user32.dll", "usr0.dll")
        {
            AllowDuplicateModuleDescriptors = true,
        };
        editor.RewriteImportModuleName(dupModuleRename);
        editor.RewriteImportModuleName(dupModuleRename);

        var reparsed = PeImageEditor.FromBytes(editor.ToArray(), "delphi_style_mod.dll");
        var imported = reparsed.GetImportedSymbols();
        imported.Count(s => string.Equals(s.ModuleName, "usr0.dll", StringComparison.OrdinalIgnoreCase)).Should().Be(3);
        imported.Count(s => string.Equals(s.ModuleName, "oleaut32.dll", StringComparison.OrdinalIgnoreCase)).Should().Be(2);
        imported.Should().NotContain(s => string.Equals(s.ModuleName, "olepro32.dll", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
#if NET10_0_OR_GREATER
    [SupportedOSPlatform("windows")]
#endif
    [Trait("Category", "Native")]
    [SuppressMessage("Security", "SCS0018", Justification = "Stages fixture binaries into test-owned temp directory.")]
    [SuppressMessage("Security", "SEC0116", Justification = "Writes patched fixture binaries into test-owned temp directory.")]
    public void FindUnresolvedImports_ResolvesHealthyFixtureAndReportsMissingModuleAndMissingSymbol()
    {
        if (TestHelpers.SkipIfNotWindows())
        {
            return;
        }

        using var fixture = new NativeFixture();
        var parentPath = fixture.GetPath("isoparent");
        var childPath = fixture.GetPath("isochild");

        var healthy = PeImportDiagnostics.FindUnresolvedImports(
            parentPath,
            new PeImportDiagnosticOptions
            {
                SearchDirectories = [fixture.DirectoryPath],
                IncludeDelayImports = true,
            });
        healthy.Should().BeEmpty();

        var missingModPath = Path.Combine(fixture.DirectoryPath, "isoparent_missing_mod.dll");
        var missingModBytes = PeImageEditor.FromFile(parentPath)
            .RewriteImportModuleName("isochild.dll", "nope0000.dll")
            .ToArray();
        File.WriteAllBytes(missingModPath, missingModBytes);

        var missingModFindings = PeImportDiagnostics.FindUnresolvedImports(
            missingModPath,
            new PeImportDiagnosticOptions
            {
                SearchDirectories = [fixture.DirectoryPath],
                IncludeDelayImports = true,
            });
        missingModFindings.Should().Contain(f =>
            f.Kind == PeUnresolvedImportKind.MissingModule
            && string.Equals(f.ModuleName, "nope0000.dll", StringComparison.OrdinalIgnoreCase));

        var missingSymPath = Path.Combine(fixture.DirectoryPath, "isochild_missing_sym.dll");
        var missingSymBytes = PeImageEditor.FromFile(childPath)
            .RewriteImportSymbol("isoleaf0.dll", "iso_sym_primary", "iso_no_such_fn")
            .ToArray();
        File.WriteAllBytes(missingSymPath, missingSymBytes);

        var missingSymFindings = PeImportDiagnostics.FindUnresolvedImports(
            missingSymPath,
            new PeImportDiagnosticOptions
            {
                SearchDirectories = [fixture.DirectoryPath],
                IncludeDelayImports = false,
            });
        missingSymFindings.Should().Contain(f =>
            f.Kind == PeUnresolvedImportKind.MissingSymbol
            && string.Equals(f.ModuleName, "isoleaf0.dll", StringComparison.OrdinalIgnoreCase)
            && string.Equals(f.SymbolName, "iso_no_such_fn", StringComparison.Ordinal));
    }

    private static byte[] BuildDelphiStyleImportPe() =>
        SyntheticPeBuilder.BuildWithOrdinaryImports(
            [
                new SyntheticImportDescriptorSpec(
                    "user32.dll",
                    [(0x0101, "IsWindow", 0), (0x0202, "FindWindowA", 0)]),
                new SyntheticImportDescriptorSpec(
                    "user32.dll",
                    [(0x0303, "MessageBoxA", 0)]),
                new SyntheticImportDescriptorSpec(
                    "olepro32.dll",
                    [(0x0001, "OleCreatePropertyFrame", 0)]),
                new SyntheticImportDescriptorSpec(
                    "oleaut32.dll",
                    [(0x0002, "SysAllocString", 0)]),
            ]);
}
