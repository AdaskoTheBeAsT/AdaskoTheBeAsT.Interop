using System;
using System.IO;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121, SCS0018, SEC0116

public class UnmanagedNewPrimitivesTests
{
    [Fact]
    public void NativeByteString_AllocateAndReadAnsiAndLatin1_RoundTrip()
    {
        NativeByteString.ReadNullTerminatedAnsi(IntPtr.Zero).Should().BeEmpty();
        NativeByteString.ReadNullTerminatedLatin1(IntPtr.Zero).Should().BeEmpty();

        using (var ansi = NativeByteString.AllocateNullTerminatedAnsi("hello-ansi"))
        {
            using var lease = ansi.AcquirePointerLease();
            NativeByteString.ReadNullTerminatedAnsi(lease.Pointer).Should().Be("hello-ansi");
        }

        using (var latin1 = NativeByteString.AllocateNullTerminatedLatin1("caf\u00E9"))
        {
            using var lease = latin1.AcquirePointerLease();
            NativeByteString.ReadNullTerminatedLatin1(lease.Pointer).Should().Be("caf\u00E9");
            NativeByteString.ReadNullTerminatedLatin1(lease.Pointer, maxBytes: 3).Should().Be("caf");
        }

        Action embeddedNull = () =>
        {
            using var _ = NativeByteString.AllocateNullTerminatedAnsi("a\0b");
        };
        embeddedNull.Should().Throw<ArgumentException>();

        Action nonLatin1 = () =>
        {
            using var _ = NativeByteString.AllocateNullTerminatedLatin1("A\u0104");
        };
        nonLatin1.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void NativeByteString_EncodingOverloads_WriteReadAndTruncate()
    {
        var buffer = new byte[8];
        var written = NativeByteString.WriteNullTerminated("ABC", buffer, 0, buffer.Length, Encoding.ASCII);
        written.Should().Be(3);
        buffer[3].Should().Be(0);
        NativeByteString.ReadNullTerminated(buffer, 0, buffer.Length, Encoding.ASCII).Should().Be("ABC");

        var truncated = NativeByteString.WriteNullTerminated("ABCDEFGHIJ", buffer, 0, buffer.Length, Encoding.ASCII, truncate: true);
        truncated.Should().Be(7);
        buffer[7].Should().Be(0);
        NativeByteString.ReadNullTerminated(buffer, 0, buffer.Length, Encoding.ASCII).Should().Be("ABCDEFG");

        // Lossy ASCII encoding handles non-ASCII via Encoding fallback without throwing.
        var lossyWritten = NativeByteString.WriteNullTerminated("A\u0104B", buffer, 0, buffer.Length, Encoding.ASCII, truncate: true);
        lossyWritten.Should().Be(3);
        NativeByteString.ReadNullTerminated(buffer, 0, buffer.Length, Encoding.ASCII).Should().Be("A?B");

#if NET10_0_OR_GREATER
        Span<byte> spanBuf = stackalloc byte[5];
        var spanWritten = NativeByteString.WriteNullTerminated("hello-world".AsSpan(), spanBuf, Encoding.UTF8, truncate: true);
        spanWritten.Should().Be(4);
        spanBuf[4].Should().Be(0);
        NativeByteString.ReadNullTerminated(spanBuf, Encoding.UTF8).Should().Be("hell");
#endif
    }

    [Fact]
    public void NativePlatform_MatchesCurrentHost()
    {
#if NET10_0_OR_GREATER
        NativePlatform.IsWindows.Should().Be(OperatingSystem.IsWindows());
#else
        NativePlatform.IsWindows.Should().Be(RuntimeInformation.IsOSPlatform(OSPlatform.Windows));
#endif
        if (NativePlatform.IsWindows)
        {
            NativePlatform.ThrowIfNotWindows("UnitTest");
            if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
            {
                NativePlatform.IsWindowsX64.Should().BeTrue();
                NativePlatform.IsWindowsX86.Should().BeFalse();
                Action notX86 = () => NativePlatform.ThrowIfNotWindowsX86("VendorX");
                notX86.Should().Throw<PlatformNotSupportedException>()
                    .WithMessage("*VendorX*Windows x86*");
                NativePlatform.ThrowIfNotWindowsX64("VendorX");
            }
            else if (RuntimeInformation.ProcessArchitecture == Architecture.X86)
            {
                NativePlatform.IsWindowsX86.Should().BeTrue();
                NativePlatform.ThrowIfNotWindowsX86("VendorX");
            }
        }
    }

    [Fact]
    public void NativeDirectoryStaging_FormatsAndSyncsIdempotently()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "interop-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var srcDir = Path.Combine(tempRoot, "src");
            var nestedSrc = Path.Combine(srcDir, "sub");
            var dstDir = Path.Combine(tempRoot, "dst");
            Directory.CreateDirectory(nestedSrc);
            File.WriteAllText(Path.Combine(srcDir, "a.txt"), "one");
            File.WriteAllText(Path.Combine(nestedSrc, "b.txt"), "two");

            NativeDirectoryStaging.FormatWorkerDirectoryPath(srcDir + Path.DirectorySeparatorChar, 7)
                .Should().Be(srcDir + "_07");

            Action badWorker = () => _ = NativeDirectoryStaging.FormatWorkerDirectoryPath(srcDir, 100);
            badWorker.Should().Throw<ArgumentOutOfRangeException>();

            var firstCopy = NativeDirectoryStaging.SyncDirectoryIfChanged(srcDir, dstDir);
            firstCopy.Should().Be(2);

            var secondCopy = NativeDirectoryStaging.SyncDirectoryIfChanged(srcDir, dstDir);
            secondCopy.Should().Be(0);

            var missingCopy = NativeDirectoryStaging.SyncDirectoryIfChanged(
                Path.Combine(tempRoot, "does-not-exist"),
                dstDir,
                skipIfMissing: true);
            missingCopy.Should().Be(0);

            Action traversal = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(
                typeof(UnmanagedNewPrimitivesTests).Assembly,
                "..\\outside",
                requireExists: false);
            traversal.Should().Throw<ArgumentException>();
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void PeImportOrdinalRedirect_ValidatesArguments()
    {
        var valid = new PeImportOrdinalRedirect(44, "user32.dll", "CharUpperBuffW");
        valid.Ordinal.Should().Be(44);
        valid.TargetSystemModuleName.Should().Be("user32.dll");
        valid.TargetExportName.Should().Be("CharUpperBuffW");

        Action zeroOrdinal = () => _ = new PeImportOrdinalRedirect(0, "kernel32.dll", "CreateFileW");
        zeroOrdinal.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
#if NET10_0_OR_GREATER
    [SupportedOSPlatform("windows")]
#endif
    [Trait("Category", "Native")]
    public void LoadedModuleMemory_ReadInt32AndUInt32AtRva_AndRedirectImportOrdinal_WorkOnNativeFixture()
    {
        if (TestHelpers.SkipIfNotWindows())
        {
            return;
        }

        using var fixture = new NativeFixture();
        var hookPath = fixture.GetPath("isohook");
        using var library = new UnmanagedLibrary(hookPath);
        var identity = LoadedModuleMemory.Inspect(library);

        var textPtr = library.GetRequiredExport("iso_hook_sum_readonly_magic");
        var textRva = checked((uint)(textPtr.ToInt64() - library.BaseAddress.ToInt64()));
        var expectedInt32 = Marshal.ReadInt32(textPtr);

        LoadedModuleMemory.ReadInt32AtRva(library, identity, textRva).Should().Be(expectedInt32);
        LoadedModuleMemory.ReadUInt32AtRva(library, identity, textRva).Should().Be(unchecked((uint)expectedInt32));

        Action missingOrdinal = () => _ = LoadedModuleMemory.RedirectImportOrdinal(
            library,
            "NONEXISTENT_ORDINAL_MOD.dll",
            1,
            new IntPtr(0x1234));
        missingOrdinal.Should().Throw<EntryPointNotFoundException>();
    }
}
