using System;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.COM.Test;

#pragma warning disable SA1121 // Use built-in type alias
#pragma warning disable CC0031, MA0051, S6640 // Comprehensive COM primitive tests and synthetic PE memory verification.
public class ComNewPrimitivesTest
{
    private const int PeHeaderOffset = 0x80;
    private const int SizeOfHeaders = 0x200;
    private const int TextRva = 0x1000;
    private const int DataRva = 0x2000;
    private const int ImageSize = 0x3000;

    [Fact]
    public void ComModuleMemoryRange_ValidatesAndCompares()
    {
        var first = new ComModuleMemoryRange(0x1234u, 0x20);
        var same = new ComModuleMemoryRange(0x1234u, 0x20);
        var diff = new ComModuleMemoryRange(0x1234u, 0x40);

        first.Rva.Should().Be(0x1234u);
        first.Length.Should().Be(0x20);
        first.Equals(same).Should().BeTrue();
        first.Equals((object)same).Should().BeTrue();
        (first == same).Should().BeTrue();
        (first != diff).Should().BeTrue();
        first.GetHashCode().Should().Be(same.GetHashCode());
        first.ToString().Should().Be("0x1234+0x20");

        Action zeroRva = () => _ = new ComModuleMemoryRange(0u, 4);
        zeroRva.Should().Throw<ArgumentOutOfRangeException>();

        Action zeroLen = () => _ = new ComModuleMemoryRange(0x1000u, 0);
        zeroLen.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ComVariantBuffer_ByteArray_RoundTripsDoublesStringsAndFreesBstrs()
    {
        var buffer = new byte[ComVariantBuffer.Variant32ByteSize * 4];
        try
        {
            ComVariantBuffer.GetVariantType(buffer, 0).Should().Be(ComVariantBuffer.VtEmpty);
            ComVariantBuffer.GetDouble(buffer, 0).Should().Be(0D);
            ComVariantBuffer.GetBstrString(buffer, 0).Should().BeEmpty();

            ComVariantBuffer.SetDouble(buffer, 0, 42.75D);
            ComVariantBuffer.GetVariantType(buffer, 0).Should().Be(ComVariantBuffer.VtR8);
            ComVariantBuffer.GetDouble(buffer, 0).Should().Be(42.75D);
            ComVariantBuffer.GetBstrString(buffer, 0).Should().BeEmpty();

            ComVariantBuffer.SetBstrString(buffer, 1, "Coil-ABC");
            ComVariantBuffer.GetVariantType(buffer, 1).Should().Be(ComVariantBuffer.VtBstr);
            ComVariantBuffer.GetBstrString(buffer, 1).Should().Be("Coil-ABC");
            ComVariantBuffer.GetDouble(buffer, 1).Should().Be(0D);

            // Overwriting BSTR -> BSTR and BSTR -> Double frees the previous BSTR cleanly.
            ComVariantBuffer.SetBstrString(buffer, 1, "Coil-XYZ");
            ComVariantBuffer.GetBstrString(buffer, 1).Should().Be("Coil-XYZ");

            ComVariantBuffer.SetBstrString(buffer, 2, "Temporary");
            ComVariantBuffer.SetDouble(buffer, 2, -12.5D);
            ComVariantBuffer.GetVariantType(buffer, 2).Should().Be(ComVariantBuffer.VtR8);
            ComVariantBuffer.GetDouble(buffer, 2).Should().Be(-12.5D);

            ComVariantBuffer.SetBstrString(buffer, 3, value: null);
            ComVariantBuffer.GetVariantType(buffer, 3).Should().Be(ComVariantBuffer.VtBstr);
            ComVariantBuffer.GetBstrString(buffer, 3).Should().BeEmpty();

            ComVariantBuffer.FreeBstrStrings(buffer);
            ComVariantBuffer.GetVariantType(buffer, 1).Should().Be(ComVariantBuffer.VtEmpty);
            ComVariantBuffer.GetVariantType(buffer, 3).Should().Be(ComVariantBuffer.VtEmpty);
            ComVariantBuffer.GetVariantType(buffer, 0).Should().Be(ComVariantBuffer.VtR8);

            Action outOfBounds = () => _ = ComVariantBuffer.GetDouble(buffer, 4);
            outOfBounds.Should().Throw<ArgumentOutOfRangeException>();

            Action badCount = () => ComVariantBuffer.FreeBstrStrings(buffer, 5);
            badCount.Should().Throw<ArgumentOutOfRangeException>();
        }
        finally
        {
            ComVariantBuffer.FreeBstrStrings(buffer);
        }
    }

#if NET10_0_OR_GREATER
    [Fact]
    public void ComVariantBuffer_Span_RoundTripsDoublesStringsAndFreesBstrs()
    {
        Span<byte> buffer = stackalloc byte[ComVariantBuffer.Variant32ByteSize * 2];
        try
        {
            ComVariantBuffer.SetDouble(buffer, 0, 123.5D);
            ComVariantBuffer.SetBstrString(buffer, 1, "DBM-v6");

            ComVariantBuffer.GetDouble(buffer, 0).Should().Be(123.5D);
            ComVariantBuffer.GetBstrString(buffer, 1).Should().Be("DBM-v6");

            ComVariantBuffer.FreeBstrStrings(buffer);
            ComVariantBuffer.GetVariantType(buffer, 1).Should().Be(ComVariantBuffer.VtEmpty);
            ComVariantBuffer.GetBstrString(buffer, 1).Should().BeEmpty();
        }
        finally
        {
            ComVariantBuffer.FreeBstrStrings(buffer);
        }
    }
#endif

    [Fact]
    public unsafe void ComModuleQuirks_WideStringShims_CopyAndConcatenateUnicodeStrings()
    {
        var strCpy = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr>)ComModuleQuirks.WideStringCopyShimPointer;
        var strCat = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr>)ComModuleQuirks.WideStringConcatShimPointer;

        strCpy(IntPtr.Zero, IntPtr.Zero).Should().Be(IntPtr.Zero);
        strCat(IntPtr.Zero, IntPtr.Zero).Should().Be(IntPtr.Zero);

        var dest = Marshal.AllocHGlobal(64 * sizeof(char));
        var src1 = Marshal.StringToHGlobalUni("Hello");
        var src2 = Marshal.StringToHGlobalUni("-World");
        try
        {
            strCpy(dest, src1).Should().Be(dest);
            Marshal.PtrToStringUni(dest).Should().Be("Hello");

            strCat(dest, src2).Should().Be(dest);
            Marshal.PtrToStringUni(dest).Should().Be("Hello-World");

            // Null source in StrCatW is a no-op; null source in StrCpyW writes NUL terminator.
            strCat(dest, IntPtr.Zero).Should().Be(dest);
            Marshal.PtrToStringUni(dest).Should().Be("Hello-World");

            strCpy(dest, IntPtr.Zero).Should().Be(dest);
            Marshal.PtrToStringUni(dest).Should().BeEmpty();
        }
        finally
        {
            Marshal.FreeHGlobal(dest);
            Marshal.FreeHGlobal(src1);
            Marshal.FreeHGlobal(src2);
        }
    }

    [Fact]
    public void ComModuleMemoryHelper_InstallShlwapiWideStringShimsAtBase_PatchesIdempotentlyAndRejectsMismatch()
    {
        var image = AllocateSyntheticPeImage(isPe32Plus: IntPtr.Size == 8);
        try
        {
            const uint strCpyRva = DataRva + 0x10u;
            const uint strCatRva = DataRva + 0x20u;
            const uint strCmpRva = DataRva + 0x30u;
            var placeholder = new IntPtr(0x11223344);

            Marshal.WriteIntPtr(image, (int)strCpyRva, placeholder);
            Marshal.WriteIntPtr(image, (int)strCatRva, placeholder);
            Marshal.WriteIntPtr(image, (int)strCmpRva, placeholder);

            ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(image, strCpyRva, strCatRva, strCmpRva);

            Marshal.ReadIntPtr(image, (int)strCpyRva).Should().Be(ComModuleQuirks.WideStringCopyShimPointer);
            Marshal.ReadIntPtr(image, (int)strCatRva).Should().Be(ComModuleQuirks.WideStringConcatShimPointer);

            // Second call is idempotent.
            ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(image, strCpyRva, strCatRva, strCmpRva);

            // Unexpected pointer triggers InvalidOperationException.
            Marshal.WriteIntPtr(image, (int)strCpyRva, new IntPtr(0x55667788));
            Action mismatch = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(
                image,
                strCpyRva,
                strCatRva,
                strCmpRva);
            mismatch.Should().Throw<InvalidOperationException>();
        }
        finally
        {
            Marshal.FreeHGlobal(image);
        }
    }

    [Fact]
    public void ComModuleMemoryHelper_ResetVb6ApartmentScratchRangesAtBase_ClearsZeroDeltaAndApartmentHeapAndRejectsInvalid()
    {
        var image = AllocateSyntheticPeImage(isPe32Plus: false);
        var aptHeap = Marshal.AllocHGlobal(ImageSize);
        try
        {
            const uint vbHeaderRva = TextRva + 0x10u;
            const uint aptImportRva = DataRva + 0x10u;
            const uint aptKeyRva = DataRva + 0x20u;
            const uint scratchRva = DataRva + 0x100u;

            var ranges = new[] { new ComModuleMemoryRange(scratchRva, 0x10) };

            // Missing VB5! signature returns false without modifying data.
            Marshal.WriteInt32(image, (int)vbHeaderRva, 0x12345678);
            Marshal.WriteInt32(image, (int)scratchRva, 0x77777777);
            ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                    image,
                    vbHeaderRva,
                    aptImportRva,
                    aptKeyRva,
                    ranges,
                    requireX86Process: false,
                    invokeApartmentOffset: (_, _) => IntPtr.Zero)
                .Should().BeFalse();
            Marshal.ReadInt32(image, (int)scratchRva).Should().Be(0x77777777);

            // Matching VB5! signature with aptDelta == 0 clears .data range in-place.
            Marshal.WriteInt32(image, (int)vbHeaderRva, 0x21354256);
            Marshal.WriteIntPtr(image, (int)aptImportRva, new IntPtr(0x1000));
            ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                    image,
                    vbHeaderRva,
                    aptImportRva,
                    aptKeyRva,
                    ranges,
                    requireX86Process: false,
                    invokeApartmentOffset: (_, _) => IntPtr.Zero)
                .Should().BeTrue();
            Marshal.ReadInt32(image, (int)scratchRva).Should().Be(0);

            // Non-zero aptDelta clears committed writable apartment heap memory.
            Marshal.WriteInt32(aptHeap, (int)scratchRva, 0x55AA55AA);
            var delta = new IntPtr(aptHeap.ToInt64() - image.ToInt64());
            ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                    image,
                    vbHeaderRva,
                    aptImportRva,
                    aptKeyRva,
                    ranges,
                    requireX86Process: false,
                    invokeApartmentOffset: (_, _) => delta)
                .Should().BeTrue();
            Marshal.ReadInt32(aptHeap, (int)scratchRva).Should().Be(0);

            // Read-only / executable .text range is rejected.
            var badRanges = new[] { new ComModuleMemoryRange(TextRva + 0x40u, 8) };
            Action clearText = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                image,
                vbHeaderRva,
                aptImportRva,
                aptKeyRva,
                badRanges,
                requireX86Process: false,
                invokeApartmentOffset: (_, _) => IntPtr.Zero);
            clearText.Should().Throw<InvalidOperationException>();
        }
        finally
        {
            Marshal.FreeHGlobal(aptHeap);
            Marshal.FreeHGlobal(image);
        }
    }

    [Fact]
    public void ComActivationScopeExtensions_CreateRequiredInstance_ThrowsWithDefaultAndCustomMessages_AndSucceedsOnRealProbe()
    {
        using var fakeScope = new FakeComActivationScope();
        var dummyClsid = new Guid(0x11111111, 0x2222, 0x3333, 0x44, 0x44, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55);

        Action defaultThrow = () => _ = fakeScope.CreateRequiredInstance<object>(dummyClsid);
        defaultThrow.Should().Throw<InvalidOperationException>()
            .WithMessage("*Object*11111111-2222-3333-4444-555555555555*");

        Action customThrow = () => _ = fakeScope.CreateRequiredInstance<object>(
            dummyClsid,
            errorMessage: "Failed to create custom vendor instance.");
        customThrow.Should().Throw<InvalidOperationException>()
            .WithMessage("Failed to create custom vendor instance.");

        var (workerDir, dllPath, manifestPath) = ProbeNativeInterop.CreateIsolatedProbeWorker("create_required");
        try
        {
            RunOnStaThread(() =>
            {
                using var lease = ComStaRuntimeLease.Activate(
                    dllPath,
                    manifestPath,
                    new ComActivationOptions
                    {
                        PreloadModules = true,
                        UnloadModulesOnDeactivate = true,
                        PumpPendingMessages = true,
                    });

                var alpha = lease.ActivationScope.CreateRequiredInstance<ProbeNativeInterop.IProbeAlpha>(
                    ProbeNativeInterop.AlphaClsid);
                alpha.Should().NotBeNull();

                var alphaFromHandle = lease.ActivationScope.CreateRequiredInstance<ProbeNativeInterop.IProbeAlpha>(
                    lease.ActivationScope.LoadedModuleHandles[0],
                    ProbeNativeInterop.AlphaClsid);
                alphaFromHandle.Should().NotBeNull();
            });
        }
        finally
        {
            ProbeNativeInterop.CleanupIsolatedProbeWorker(workerDir);
        }
    }

    [Fact]
    public void NanoServerOptions_PrepareProcessWithFlags_EnablesMonotonicallyAndIsIdempotent()
    {
        try
        {
            NanoServerOptions.ResetToEnvironmentDefaults();
            NanoServerOptions.EnableLegacyOle2Shim = false;
            NanoServerOptions.EnableDispenserManagerFallback = false;

            NanoServerOptions.PrepareProcess(enableLegacyOle2Shim: true, enableDispenserManagerFallback: false);
            NanoServerOptions.EnableLegacyOle2Shim.Should().BeTrue();
            NanoServerOptions.EnableDispenserManagerFallback.Should().BeFalse();

            // Calling again with false preserves already-enabled flags (monotonic).
            NanoServerOptions.PrepareProcess(enableLegacyOle2Shim: false, enableDispenserManagerFallback: true);
            NanoServerOptions.EnableLegacyOle2Shim.Should().BeTrue();
            NanoServerOptions.EnableDispenserManagerFallback.Should().BeTrue();

            // Fast-path idempotent call.
            NanoServerOptions.PrepareProcess(enableLegacyOle2Shim: true, enableDispenserManagerFallback: true);
            NanoServerOptions.EnableLegacyOle2Shim.Should().BeTrue();
            NanoServerOptions.EnableDispenserManagerFallback.Should().BeTrue();
        }
        finally
        {
            NanoServerOptions.ResetToEnvironmentDefaults();
        }
    }

    private static unsafe IntPtr AllocateSyntheticPeImage(bool isPe32Plus)
    {
        var basePtr = Marshal.AllocHGlobal(ImageSize);
        var bytes = (byte*)basePtr.ToPointer();
        for (var i = 0; i < ImageSize; i++)
        {
            bytes[i] = 0;
        }

        // DOS header
        Marshal.WriteInt16(basePtr, 0, 0x5A4D);
        Marshal.WriteInt32(basePtr, 0x3C, PeHeaderOffset);

        // PE signature + COFF header
        Marshal.WriteInt32(basePtr, PeHeaderOffset, 0x00004550);
        const int coffOffset = PeHeaderOffset + 4;
        Marshal.WriteInt16(basePtr, coffOffset + 2, 2); // 2 sections: .text + .data
        var optHeaderSize = isPe32Plus ? (short)0xF0 : (short)0xE0;
        Marshal.WriteInt16(basePtr, coffOffset + 16, optHeaderSize);

        // Optional header
        const int optOffset = coffOffset + 20;
        Marshal.WriteInt16(basePtr, optOffset, isPe32Plus ? (short)0x020B : (short)0x010B);
        Marshal.WriteInt32(basePtr, optOffset + 56, ImageSize);
        Marshal.WriteInt32(basePtr, optOffset + 60, SizeOfHeaders);

        // Section 0: .text (executable, read-only)
        var sec0 = optOffset + optHeaderSize;
        Marshal.WriteInt32(basePtr, sec0 + 8, 0x1000);
        Marshal.WriteInt32(basePtr, sec0 + 12, TextRva);
        Marshal.WriteInt32(basePtr, sec0 + 16, 0x1000);
        Marshal.WriteInt32(basePtr, sec0 + 36, 0x60000020); // Executable readable code section.

        // Section 1: .data (writable, non-executable)
        var sec1 = sec0 + 40;
        Marshal.WriteInt32(basePtr, sec1 + 8, 0x1000);
        Marshal.WriteInt32(basePtr, sec1 + 12, DataRva);
        Marshal.WriteInt32(basePtr, sec1 + 16, 0x1000);
        Marshal.WriteInt32(basePtr, sec1 + 36, unchecked((int)0xC0000040)); // Writable readable initialized data section.

        return basePtr;
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        captured?.Throw();
    }
}
#pragma warning restore S6640
#pragma warning restore SA1121
