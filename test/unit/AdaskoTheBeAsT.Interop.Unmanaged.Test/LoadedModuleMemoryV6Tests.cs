using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

#if NET10_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
[Trait("Category", "Native")]
public class LoadedModuleMemoryV6Tests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetPtrFn();

    [Fact]
    [SuppressMessage("Security", "SCS0018", Justification = "Copies test DLLs into fixture-owned private subdirectory.")]
    public void PointerAtRvaHelpers_ReadWriteVerifiedAndExchangeAtomically_AndRejectExecutableOrMismatchedTargets()
    {
        if (TestHelpers.SkipIfNotWindows())
        {
            return;
        }

        using var fixture = new NativeFixture();
        var privateDir = Path.Combine(fixture.DirectoryPath, "ptr_rva_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(privateDir);
        File.Copy(fixture.GetPath("isohookdep"), Path.Combine(privateDir, "isohookdep.dll"), overwrite: true);
        var stagedHook = Path.Combine(privateDir, "isohook.dll");
        File.Copy(fixture.GetPath("isohook"), stagedHook, overwrite: true);

        using var library = new UnmanagedLibrary(stagedHook);
        using var handle = UnmanagedLibrary.LoadLibrary(stagedHook);
        var identity = LoadedModuleMemory.Inspect(library);

        var dataPtr = library.GetUnmanagedFunction<GetPtrFn>("iso_hook_get_data_scratch_ptr")!();
        var rdataPtr = library.GetUnmanagedFunction<GetPtrFn>("iso_hook_get_readonly_magic_ptr")!();
        var textPtr = library.GetRequiredExport("iso_hook_sum_readonly_magic");

        var dataRva = checked((uint)(dataPtr.ToInt64() - library.BaseAddress.ToInt64()));
        var rdataRva = checked((uint)(rdataPtr.ToInt64() - library.BaseAddress.ToInt64()));
        var textRva = checked((uint)(textPtr.ToInt64() - library.BaseAddress.ToInt64()));

        var initial = LoadedModuleMemory.ReadPointerAtRva(library, identity, dataRva);
        LoadedModuleMemory.ReadPointerAtRva(handle, identity, dataRva).Should().Be(initial);

        var firstReplacement = new IntPtr(0x12345678);
        var secondReplacement = new IntPtr(0x00ABCDEF);

        // Verified pointer write + idempotency
        LoadedModuleMemory.WriteVerifiedPointerAtRva(library, identity, dataRva, initial, firstReplacement);
        LoadedModuleMemory.WriteVerifiedPointerAtRva(library, identity, dataRva, initial, firstReplacement);
        LoadedModuleMemory.ReadPointerAtRva(library, identity, dataRva).Should().Be(firstReplacement);

        // Verified mismatch fails closed
        Action mismatch = () => LoadedModuleMemory.WriteVerifiedPointerAtRva(
            handle,
            identity,
            dataRva,
            new IntPtr(0x0BADF00D),
            secondReplacement);
        mismatch.Should().Throw<BadImageFormatException>();

        // Atomic exchange on writable .data slot (both UnmanagedLibrary and SafeLibraryHandle overloads)
        var prev1 = LoadedModuleMemory.ExchangeWritablePointerAtRva(library, identity, dataRva, secondReplacement);
        prev1.Should().Be(firstReplacement);
        LoadedModuleMemory.ReadPointerAtRva(library, identity, dataRva).Should().Be(secondReplacement);

        var prev2 = LoadedModuleMemory.ExchangeWritablePointerAtRva(handle, identity, dataRva, initial);
        prev2.Should().Be(secondReplacement);
        LoadedModuleMemory.ReadPointerAtRva(library, identity, dataRva).Should().Be(initial);

        // ExchangeWritablePointerAtRva rejects read-only and executable sections
        Action exchangeRdata = () => _ = LoadedModuleMemory.ExchangeWritablePointerAtRva(library, identity, rdataRva, IntPtr.Zero);
        Action exchangeText = () => _ = LoadedModuleMemory.ExchangeWritablePointerAtRva(library, identity, textRva, IntPtr.Zero);
        exchangeRdata.Should().Throw<InvalidOperationException>();
        exchangeText.Should().Throw<InvalidOperationException>();
    }
}
