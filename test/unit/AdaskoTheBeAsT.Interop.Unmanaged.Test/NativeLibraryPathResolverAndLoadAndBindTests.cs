using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

public class NativeLibraryPathResolverAndLoadAndBindTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AddDelegate(
        int a,
        int b);

    [Fact]
    public void FormatLibraryFileName_ShouldFormatAcrossPlatformsAndPrefixes()
    {
        NativeLibraryPathResolver.FormatLibraryFileName("yara_x_capi", isWindows: true, isMacOs: false)
            .Should().Be("yara_x_capi.dll");
        NativeLibraryPathResolver.FormatLibraryFileName("yara_x_capi.DLL", isWindows: true, isMacOs: false)
            .Should().Be("yara_x_capi.DLL");

        NativeLibraryPathResolver.FormatLibraryFileName("yara_x_capi", isWindows: false, isMacOs: true)
            .Should().Be("libyara_x_capi.dylib");
        NativeLibraryPathResolver.FormatLibraryFileName("librdkafka", isWindows: false, isMacOs: true, prependUnixLibPrefix: false)
            .Should().Be("librdkafka.dylib");
        NativeLibraryPathResolver.FormatLibraryFileName("libfoo.dylib", isWindows: false, isMacOs: true)
            .Should().Be("libfoo.dylib");

        NativeLibraryPathResolver.FormatLibraryFileName("yara_x_capi", isWindows: false, isMacOs: false)
            .Should().Be("libyara_x_capi.so");
        NativeLibraryPathResolver.FormatLibraryFileName("liberty", isWindows: false, isMacOs: false)
            .Should().Be("libliberty.so");
        NativeLibraryPathResolver.FormatLibraryFileName("librdkafka", isWindows: false, isMacOs: false, prependUnixLibPrefix: false)
            .Should().Be("librdkafka.so");
        NativeLibraryPathResolver.FormatLibraryFileName("libfoo.so", isWindows: false, isMacOs: false)
            .Should().Be("libfoo.so");
        NativeLibraryPathResolver.FormatLibraryFileName("libfoo.so.1", isWindows: false, isMacOs: false)
            .Should().Be("libfoo.so.1");

        var currentOsName = NativeLibraryPathResolver.FormatLibraryFileName("yara_x_capi");
        currentOsName.Should().NotBeNullOrWhiteSpace();
#if NET10_0_OR_GREATER
        var isWindows = OperatingSystem.IsWindows();
        var isMacOs = OperatingSystem.IsMacOS();
#else
        var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        var isMacOs = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
#endif
        var unixExpected = isMacOs ? "libyara_x_capi.dylib" : "libyara_x_capi.so";
        var expected = isWindows ? "yara_x_capi.dll" : unixExpected;
        currentOsName.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\0name")]
    [InlineData("dir/foo.dll")]
    [InlineData("dir\\foo.dll")]
    [InlineData("C:foo.dll")]
    [InlineData(".")]
    [InlineData("..")]
    public void FormatLibraryFileName_InvalidInput_ShouldThrowArgumentException(string? invalidName)
    {
        Action act = () => _ = NativeLibraryPathResolver.FormatLibraryFileName(invalidName!, isWindows: true, isMacOs: false);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("linux-musl-x64", true)]
    [InlineData("linux-MUSL-arm64", true)]
    [InlineData("alpine.3.21-x64", true)]
    [InlineData("ALPINE-arm64", true)]
    [InlineData("linux-x64", false)]
    [InlineData("ubuntu.24.04-x64", false)]
    [InlineData("win-x64", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsMuslRuntimeIdentifier_ShouldClassifyCorrectly(
        string? rid,
        bool expected)
    {
        NativeLibraryPathResolver.IsMuslRuntimeIdentifier(rid).Should().Be(expected);
    }

    [Fact]
    public void DetectMuslLinux_ShouldCheckLoaderPairsForEachArchitecture()
    {
        Action nullPredicate = () => _ = NativeLibraryPathResolver.DetectMuslLinux(Architecture.X64, null!);
        nullPredicate.Should().Throw<ArgumentNullException>().WithParameterName("fileExists");

        NativeLibraryPathResolver.DetectMuslLinux(
                Architecture.X64,
                static p => string.Equals(p, "/lib/ld-musl-x86_64.so.1", StringComparison.Ordinal))
            .Should().BeTrue();

        NativeLibraryPathResolver.DetectMuslLinux(
                Architecture.X64,
                static p => string.Equals(p, "/lib/ld-musl-x86_64.so.1", StringComparison.Ordinal)
                            || string.Equals(p, "/lib64/ld-linux-x86-64.so.2", StringComparison.Ordinal))
            .Should().BeFalse();

        NativeLibraryPathResolver.DetectMuslLinux(
                Architecture.Arm64,
                static p => string.Equals(p, "/lib/ld-musl-aarch64.so.1", StringComparison.Ordinal))
            .Should().BeTrue();

        NativeLibraryPathResolver.DetectMuslLinux(
                Architecture.X86,
                static p => string.Equals(p, "/lib/ld-musl-i386.so.1", StringComparison.Ordinal))
            .Should().BeTrue();

        NativeLibraryPathResolver.DetectMuslLinux(
                Architecture.Arm,
                static p => string.Equals(p, "/lib/ld-musl-armhf.so.1", StringComparison.Ordinal))
            .Should().BeTrue();

        NativeLibraryPathResolver.DetectMuslLinux(Architecture.X64, static _ => false)
            .Should().BeFalse();
    }

    [Fact]
    public void GetFallbackRuntimeIdentifier_ShouldMapOsMuslAndArchitecture()
    {
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: true, isMacOs: false, Architecture.X64).Should().Be("win-x64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: true, isMacOs: false, Architecture.X86).Should().Be("win-x86");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: true, isMacOs: false, Architecture.Arm64).Should().Be("win-arm64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: true, Architecture.Arm64).Should().Be("osx-arm64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: true, Architecture.X64).Should().Be("osx-x64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: false, Architecture.X64, "ubuntu.24.04-x64", isMuslLinux: false)
            .Should().Be("linux-x64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: false, Architecture.X64, "alpine.3.21-x64", isMuslLinux: false)
            .Should().Be("linux-musl-x64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: false, Architecture.Arm64, "linux-arm64", isMuslLinux: true)
            .Should().Be("linux-musl-arm64");
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier(isWindows: false, isMacOs: false, Architecture.Arm, runtimeIdentifier: null, isMuslLinux: false)
            .Should().Be("linux-arm");

        NativeLibraryPathResolver.GetCurrentRuntimeIdentifier().Should().NotBeNullOrWhiteSpace();
        NativeLibraryPathResolver.GetFallbackRuntimeIdentifier().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GetSearchCandidates_ShouldOrderAndDeduplicateAndIncludeExtraProbeDirectories()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "interop-probe-test");
        var candidates = NativeLibraryPathResolver.GetSearchCandidates(
            baseDir,
            "libsample.so",
            "ubuntu.24.04-x64",
            "linux-x64",
            ["  ", null!, "CustomLib", "CustomLib"]);

        candidates.Should().Equal(
            Path.Combine(baseDir, "runtimes", "ubuntu.24.04-x64", "native", "libsample.so"),
            Path.Combine(baseDir, "runtimes", "linux-x64", "native", "libsample.so"),
            Path.Combine(baseDir, "libsample.so"),
            Path.Combine(baseDir, "CustomLib", "libsample.so"));

        var deduped = NativeLibraryPathResolver.GetSearchCandidates(
            baseDir,
            "sample.dll",
            "win-x64",
            "WIN-X64");

        deduped.Should().Equal(
            Path.Combine(baseDir, "runtimes", "win-x64", "native", "sample.dll"),
            Path.Combine(baseDir, "sample.dll"));

        Action nulInExtra = () => _ = NativeLibraryPathResolver.GetSearchCandidates(
            baseDir,
            "sample.dll",
            "win-x64",
            "win-x64",
            ["bad\0dir"]);
        nulInExtra.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Resolve_ShouldHandleConfiguredOverridesAndValidation()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "interop-resolve-test");

        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    ConfiguredPath = "  custom_name.so  ",
                    BaseDirectory = baseDir,
                    DirectoryExists = static _ => false,
                })
            .Should().Be("custom_name.so");

        var configuredDir = Path.Combine(baseDir, "override-dir");
        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    ConfiguredPath = configuredDir,
                    BaseDirectory = baseDir,
                    DirectoryExists = p => string.Equals(p, configuredDir, StringComparison.Ordinal),
                })
            .Should().Be(Path.GetFullPath(Path.Combine(configuredDir, "libsample.so")));

        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    ConfiguredPath = Path.Combine("sub", "libsample.so"),
                    BaseDirectory = baseDir,
                    DirectoryExists = static _ => false,
                })
            .Should().Be(Path.GetFullPath(Path.Combine("sub", "libsample.so")));

        Action nullOptions = () => _ = NativeLibraryPathResolver.Resolve("libsample.so", (NativeLibraryPathResolutionOptions)null!);
        nullOptions.Should().Throw<ArgumentNullException>().WithParameterName("options");

        Action nulConfigured = () => _ = NativeLibraryPathResolver.Resolve("libsample.so", "bad\0path");
        nulConfigured.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Resolve_ShouldRespectProbePrecedenceAndBareFallback()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "interop-resolve-probe-test");
        var ridCandidate = Path.Combine(baseDir, "runtimes", "alpine.3.21-x64", "native", "libsample.so");
        var fallbackCandidate = Path.Combine(baseDir, "runtimes", "linux-musl-x64", "native", "libsample.so");
        var extraCandidate = Path.Combine(baseDir, "NativeSubdir", "libsample.so");

        var both = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ridCandidate, fallbackCandidate };
        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    BaseDirectory = baseDir,
                    RuntimeIdentifier = "alpine.3.21-x64",
                    FallbackRuntimeIdentifier = "linux-musl-x64",
                    AdditionalProbeDirectories = ["NativeSubdir"],
                    FileExists = both.Contains,
                })
            .Should().Be(Path.GetFullPath(ridCandidate));

        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    BaseDirectory = baseDir,
                    RuntimeIdentifier = "alpine.3.21-x64",
                    FallbackRuntimeIdentifier = "linux-musl-x64",
                    AdditionalProbeDirectories = ["NativeSubdir"],
                    FileExists = p => string.Equals(p, fallbackCandidate, StringComparison.OrdinalIgnoreCase),
                })
            .Should().Be(Path.GetFullPath(fallbackCandidate));

        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    BaseDirectory = baseDir,
                    RuntimeIdentifier = "alpine.3.21-x64",
                    FallbackRuntimeIdentifier = "linux-musl-x64",
                    AdditionalProbeDirectories = ["NativeSubdir"],
                    FileExists = p => string.Equals(p, extraCandidate, StringComparison.OrdinalIgnoreCase),
                })
            .Should().Be(Path.GetFullPath(extraCandidate));

        NativeLibraryPathResolver.Resolve(
                "libsample.so",
                new NativeLibraryPathResolutionOptions
                {
                    BaseDirectory = baseDir,
                    RuntimeIdentifier = "alpine.3.21-x64",
                    FallbackRuntimeIdentifier = "linux-musl-x64",
                    FileExists = static _ => false,
                })
            .Should().Be("libsample.so");
    }

    [Fact]
    [Trait("Category", "Native")]
    public void UnmanagedLibrary_LoadAndBind_ShouldTransferOwnershipOnSuccessAndDisposeOnFailure()
    {
        using var fixture = new NativeFixture();

        Action nullBinder = () => _ = UnmanagedLibrary.LoadAndBind<object>(fixture.LibraryPath, null!);
        nullBinder.Should().Throw<ArgumentNullException>().WithParameterName("binder");

        Action invalidPath = () => _ = UnmanagedLibrary.LoadAndBind("  ", static lib => lib);
        invalidPath.Should().Throw<ArgumentException>().WithParameterName("fileName");

        using var bound = UnmanagedLibrary.LoadAndBind(
            fixture.LibraryPath,
            static lib => new BoundFixture(lib, lib.GetRequiredUnmanagedFunction<AddDelegate>("fixture_add")));
        bound.Add(19, 23).Should().Be(42);
        bound.Library.SafeHandle.IsClosed.Should().BeFalse();

        UnmanagedLibrary? captured = null;
        Action failingBind = () => _ = UnmanagedLibrary.LoadAndBind(
            fixture.LibraryPath,
            lib =>
            {
                captured = lib;
                _ = lib.GetRequiredExport("fixture_export_that_does_not_exist");
                return lib;
            });

        failingBind.Should().Throw<EntryPointNotFoundException>();
        captured.Should().NotBeNull();
        captured.SafeHandle.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void NativeUtf8Input_ValidateNoEmbeddedNull_ShouldAcceptValidAndRejectEmbeddedNull()
    {
        NativeUtf8Input.ValidateNoEmbeddedNull((string?)null);
        NativeUtf8Input.ValidateNoEmbeddedNull(string.Empty);
        NativeUtf8Input.ValidateNoEmbeddedNull("hello-world-żółć-🚀");

        const string invalidIdentifier = "prefix\0suffix";
#pragma warning disable S3236 // Intentionally testing explicit paramName override.
        Action explicitParam = () => NativeUtf8Input.ValidateNoEmbeddedNull(invalidIdentifier, "customParam");
#pragma warning restore S3236
        explicitParam.Should().Throw<ArgumentException>().WithParameterName("customParam");

#if NET10_0_OR_GREATER
        Action callerExpression = () => NativeUtf8Input.ValidateNoEmbeddedNull(invalidIdentifier);
        callerExpression.Should().Throw<ArgumentException>().WithParameterName(nameof(invalidIdentifier));

        NativeUtf8Input.ValidateNoEmbeddedNull("clean-span".AsSpan());
#pragma warning disable S3236 // Intentionally testing explicit paramName override.
        Action spanInvalid = () => NativeUtf8Input.ValidateNoEmbeddedNull("a\0b".AsSpan(), "spanArg");
#pragma warning restore S3236
        spanInvalid.Should().Throw<ArgumentException>().WithParameterName("spanArg");
#endif
    }

    [Fact]
    public void UnmanagedScratchBuffer_AllocateCopy_ShouldCopyBytesAndValidateBounds()
    {
        var source = new byte[] { 10, 20, 30, 40, 50 };

        using (var fullCopy = UnmanagedScratchBuffer.AllocateCopy(source))
        {
            fullCopy.ByteLength.Should().Be(source.Length);
            using var lease = fullCopy.AcquirePointerLease();
            var roundtrip = new byte[source.Length];
            Marshal.Copy(lease.Pointer, roundtrip, 0, source.Length);
            roundtrip.Should().Equal(source);
        }

        using (var sliceCopy = UnmanagedScratchBuffer.AllocateCopy(source, 1, 3))
        {
            sliceCopy.ByteLength.Should().Be(3);
            using var lease = sliceCopy.AcquirePointerLease();
            var roundtrip = new byte[3];
            Marshal.Copy(lease.Pointer, roundtrip, 0, 3);
            roundtrip.Should().Equal(20, 30, 40);
        }

        Action nullArray = () => _ = UnmanagedScratchBuffer.AllocateCopy((byte[])null!);
        nullArray.Should().Throw<ArgumentNullException>().WithParameterName("data");

        byte[] emptyBytes = [];
        Action emptyArray = () => _ = UnmanagedScratchBuffer.AllocateCopy(emptyBytes);
        emptyArray.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("count");

        Action badOffset = () => _ = UnmanagedScratchBuffer.AllocateCopy(source, -1, 2);
        badOffset.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("offset");

        Action badCount = () => _ = UnmanagedScratchBuffer.AllocateCopy(source, 3, 5);
        badCount.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("count");

#if NET10_0_OR_GREATER
        using (var spanCopy = UnmanagedScratchBuffer.AllocateCopy(source.AsSpan(2, 2)))
        {
            spanCopy.ByteLength.Should().Be(2);
            using var lease = spanCopy.AcquirePointerLease();
            lease.GetSpan().ToArray().Should().Equal(30, 40);
        }

        Action emptySpan = () => _ = UnmanagedScratchBuffer.AllocateCopy((ReadOnlySpan<byte>)[]);
        emptySpan.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("data");
#endif
    }

    private sealed class BoundFixture(
        UnmanagedLibrary library,
        AddDelegate add) : IDisposable
    {
        public UnmanagedLibrary Library { get; } = library;

        public AddDelegate Add { get; } = add;

        public void Dispose()
        {
#pragma warning disable IDISP007 // BoundFixture takes ownership of the UnmanagedLibrary returned by LoadAndBind.
            Library.Dispose();
#pragma warning restore IDISP007
        }
    }
}
