using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121
#pragma warning disable IDISP001
#pragma warning disable IDISP004

[Trait("Category", "Native")]
public class IsolatedLibrarySetV6Tests
{
    [Fact]
    [SuppressMessage("Security", "SCS0018", Justification = "Creates test-owned temporary isolation root.")]
    public void GetOrCreatePinned_ReusesPinnedHandlesAcrossLeaseRecycles()
    {
        if (TestHelpers.SkipIfNotWindows())
        {
            return;
        }

        using var fixture = new NativeFixture();
        var isolationRoot = Path.Combine(Path.GetTempPath(), "unmanaged-iso-v6-pin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(isolationRoot);

        var leafPath = fixture.GetPath("isoleaf0");
        var pinnedOptions = new IsolatedLibrarySetOptions
        {
            SourceDirectory = fixture.DirectoryPath,
            IsolationRootDirectory = isolationRoot,
            NamespaceId = "pin1",
            WorkerIndex = 0,
            PinModulesForProcessLifetime = true,
            Modules =
            [
                new IsolatedModuleSpecification("isoleaf0.dll")
                {
                    AlwaysRenameWithWorkerSuffix = true,
                    ValidationOptions = new PeImageValidationOptions
                    {
                        ExpectedFileLength = new FileInfo(leafPath).Length,
                        ExpectedMachine = PeImageValidationOptions.ForCurrentProcessArchitecture().ExpectedMachine,
                    },
                },
            ],
        };

        IntPtr firstBase;
        using (var firstLease = IsolatedLibrarySet.GetOrCreatePinned(pinnedOptions))
        {
            firstLease.IsProcessPinned.Should().BeTrue();
            firstLease.IsSharedPinnedInstance.Should().BeTrue();
            firstBase = firstLease.GetLibrary("isoleaf0").BaseAddress;
            firstBase.Should().NotBe(IntPtr.Zero);
        }

        using (var secondLease = IsolatedLibrarySet.GetOrCreatePinned(pinnedOptions))
        {
            secondLease.IsProcessPinned.Should().BeTrue();
            secondLease.IsSharedPinnedInstance.Should().BeTrue();
            secondLease.GetLibrary("isoleaf0").BaseAddress.Should().Be(firstBase);
        }

        var mismatchedOptions = CreateMismatchedPinnedOptions(fixture.DirectoryPath, isolationRoot);
        Action mismatched = () => _ = IsolatedLibrarySet.GetOrCreatePinned(mismatchedOptions);
        mismatched.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    [SuppressMessage("Security", "SCS0018", Justification = "Creates test-owned temporary isolation root.")]
    public void GetOrCreatePinned_RejectsUnpinnedFlag_AndPerModuleValidationRejectsWrongLength()
    {
        if (TestHelpers.SkipIfNotWindows())
        {
            return;
        }

        using var fixture = new NativeFixture();
        var isolationRoot = Path.Combine(Path.GetTempPath(), "unmanaged-iso-v6-val-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(isolationRoot);

        var unpinnedOptions = new IsolatedLibrarySetOptions
        {
            SourceDirectory = fixture.DirectoryPath,
            IsolationRootDirectory = isolationRoot,
            WorkerIndex = 0,
            PinModulesForProcessLifetime = false,
            Modules = [new IsolatedModuleSpecification("isoleaf0.dll")],
        };
        Action callUnpinned = () => _ = IsolatedLibrarySet.GetOrCreatePinned(unpinnedOptions);
        callUnpinned.Should().Throw<ArgumentException>();

        var badValOptions = new IsolatedLibrarySetOptions
        {
            SourceDirectory = fixture.DirectoryPath,
            IsolationRootDirectory = isolationRoot,
            WorkerIndex = 1,
            Modules =
            [
                new IsolatedModuleSpecification("isoleaf0.dll")
                {
                    ValidationOptions = new PeImageValidationOptions
                    {
                        ExpectedFileLength = 12345L,
                    },
                },
            ],
        };
        Action create = () => _ = IsolatedLibrarySet.Create(badValOptions);
        create.Should().Throw<BadImageFormatException>();
    }

    private static IsolatedLibrarySetOptions CreateMismatchedPinnedOptions(string sourceDir, string isolationRoot) =>
        new()
        {
            SourceDirectory = sourceDir,
            IsolationRootDirectory = isolationRoot,
            NamespaceId = "pin1",
            WorkerIndex = 0,
            PinModulesForProcessLifetime = true,
            Modules =
            [
                new IsolatedModuleSpecification("isoleaf0.dll"),
                new IsolatedModuleSpecification("isochild.dll"),
            ],
        };
}
