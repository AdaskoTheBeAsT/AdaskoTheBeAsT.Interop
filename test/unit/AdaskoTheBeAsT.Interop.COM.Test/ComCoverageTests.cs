using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.COM.Test;

#pragma warning disable SA1121 // Use built-in type alias
#pragma warning disable CA2000, CC0031, IDISP001, IDISP004, IDISP007, MA0051, S6640, SCS0018, SEC0116

public class ComCoverageTests
{
    private const int PeHeaderOffset = 0x80;
    private const int SizeOfHeaders = 0x200;
    private const int TextRva = 0x1000;
    private const int DataRva = 0x2000;
    private const int ImageSize = 0x3000;

    [Fact]
    public void ComExecutorExtensions_DispatchesAllOverloadsAndValidatesNullExecutor()
    {
        var descriptors = new List<ComPathDescriptor> { new("a.dll", "a.manifest") };
        var options = new ComActivationOptions();

        const IComExecutor? NullExecutor = null;
        Action nullAct1 = () => _ = NullExecutor!.Activate("a.dll", "a.manifest", options);
        Action nullActMany = () => _ = NullExecutor!.Activate(descriptors, options);
        Action nullDeact = () => _ = NullExecutor!.Deactivate(new FakeComActivationScope());
        Action nullExec1 = () => _ = NullExecutor!.Execute("a.dll", "a.manifest", static () => { }, options);
        Action nullExecMany = () => _ = NullExecutor!.Execute(descriptors, static () => { }, options);
        Action nullCreate1 = () => _ = NullExecutor!.Create("a.dll", "a.manifest", static () => new object(), options);
        Action nullCreateMany = () => _ = NullExecutor!.Create(descriptors, static () => new object(), options);

        nullAct1.Should().Throw<ArgumentNullException>();
        nullActMany.Should().Throw<ArgumentNullException>();
        nullDeact.Should().Throw<ArgumentNullException>();
        nullExec1.Should().Throw<ArgumentNullException>();
        nullExecMany.Should().Throw<ArgumentNullException>();
        nullCreate1.Should().Throw<ArgumentNullException>();
        nullCreateMany.Should().Throw<ArgumentNullException>();

        var fake = new FakeComActivationExecutor();
        IComExecutor executor = fake;
        using var scope = executor.Activate("a.dll", "a.manifest", options).Value!;
        using var scopeMany = executor.Activate(descriptors, options).Value!;
        executor.Deactivate(scope).Success.Should().BeTrue();
        executor.Execute("a.dll", "a.manifest", static () => { }, options).Success.Should().BeTrue();
        executor.Execute(descriptors, static () => { }, options).Success.Should().BeTrue();
        executor.Create("a.dll", "a.manifest", static () => new object(), options).Success.Should().BeTrue();
        executor.Create(descriptors, static () => new object(), options).Success.Should().BeTrue();

        fake.Calls.Should().Equal(
            "Activate1",
            "ActivateMany",
            "Deactivate",
            "Execute1Options",
            "ExecuteManyOptions",
            "Create1Options",
            "CreateManyOptions");
    }

    [Fact]
    public void ComActivationScopeExtensions_CoversGenericScopeResolutionIidCreationAndTrackObjectRollback()
    {
        var clsid = new Guid(0x11111111, 0x2222, 0x3333, 0x44, 0x44, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55);
        var iid = ProbeNativeInterop.IUnknownIid;

        // Generic IComActivationScope with empty handles -> descriptive failure
        using var emptyScope = new FakeConfigurableComActivationScope([]);
        var emptyRes = emptyScope.CreateInstance(clsid, iid, moduleIndex: 0);
        emptyRes.Success.Should().BeFalse();
        emptyRes.Exception.Should().BeOfType<InvalidOperationException>();

        // Generic IComActivationScope with out-of-range moduleIndex
        using var oneHandleScope = new FakeConfigurableComActivationScope([(IntPtr)0x1234]);
        var negRes = oneHandleScope.CreateInstance(clsid, iid, moduleIndex: -1);
        negRes.Success.Should().BeFalse();
        negRes.Exception.Should().BeOfType<ArgumentOutOfRangeException>();

        var hiRes = oneHandleScope.CreateInstance(clsid, iid, moduleIndex: 5);
        hiRes.Success.Should().BeFalse();
        hiRes.Exception.Should().BeOfType<ArgumentOutOfRangeException>();

        // Generic IComActivationScope with IntPtr.Zero handle entry
        using var zeroHandleScope = new FakeConfigurableComActivationScope([IntPtr.Zero]);
        var zeroEntryRes = zeroHandleScope.CreateInstance(clsid, iid, moduleIndex: 0);
        zeroEntryRes.Success.Should().BeFalse();
        zeroEntryRes.Exception.Should().BeOfType<ArgumentException>();

        // CreateRequiredInstance overloads throwing default and custom messages
        Action reqIidDefault = () => _ = emptyScope.CreateRequiredInstance(clsid, iid);
        reqIidDefault.Should().Throw<InvalidOperationException>();
        Action reqIidCustom = () => _ = emptyScope.CreateRequiredInstance(clsid, iid, errorMessage: "custom iid error");
        reqIidCustom.Should().Throw<InvalidOperationException>().WithMessage("custom iid error");
        Action reqHandleDefault = () => _ = emptyScope.CreateRequiredInstance<object>(IntPtr.Zero, clsid);
        reqHandleDefault.Should().Throw<InvalidOperationException>();

        // Real COM activation: IID creation, explicit handle creation, and TrackObject throwing triggers ReleaseTrackedCandidate
        var (workerDir, dllPath, manifestPath) = ProbeNativeInterop.CreateIsolatedProbeWorker("scope_ext_cov");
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

                var moduleHandle = lease.ActivationScope.LoadedModuleHandles[0];
                var byIid = lease.ActivationScope.CreateRequiredInstance(
                    ProbeNativeInterop.AlphaClsid,
                    ProbeNativeInterop.AlphaIid);
                byIid.Should().NotBeNull();

                // Generic IComActivationScope wrapper whose TrackObject throws verifies ReleaseTrackedCandidate rollback
                using var throwingTrackScope = new FakeConfigurableComActivationScope(
                    [moduleHandle],
                    onTrackObject: static _ => throw new InvalidOperationException("track failed"));

                var trackFailIid = throwingTrackScope.CreateInstance(
                    ProbeNativeInterop.AlphaClsid,
                    ProbeNativeInterop.AlphaIid,
                    moduleIndex: 0,
                    trackObject: true);
                trackFailIid.Success.Should().BeFalse();
                trackFailIid.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("track failed");

                var trackFailTyped = throwingTrackScope.CreateInstance<ProbeNativeInterop.IProbeAlpha>(
                    moduleHandle,
                    ProbeNativeInterop.AlphaClsid,
                    trackObject: true);
                trackFailTyped.Success.Should().BeFalse();
                trackFailTyped.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("track failed");
            });
        }
        finally
        {
            ProbeNativeInterop.CleanupIsolatedProbeWorker(workerDir);
        }
    }

    [Fact]
    public void ComModuleMemoryHelper_CoversSyntheticPeInspectionSlotsShimsAndValidation()
    {
        var image = AllocateSyntheticPeImage(isPe32Plus: IntPtr.Size == 8);
        try
        {
            // ReleaseStaticInterfaceSlotsAtBase: releases non-zero writable slots and skips zero slots
            const uint slot1 = DataRva + 0x10;
            const uint slot2 = DataRva + 0x20;
            Marshal.WriteIntPtr(image, (int)slot1, (IntPtr)0x5555);
            Marshal.WriteIntPtr(image, (int)slot2, IntPtr.Zero);

            var releasedPtrs = new List<IntPtr>();
            var released = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(
                image,
                [slot1, slot2],
                releasedPtrs.Add);
            released.Should().Be(1);
            releasedPtrs.Should().Equal((IntPtr)0x5555);
            Marshal.ReadIntPtr(image, (int)slot1).Should().Be(IntPtr.Zero);

            // Reject zero RVA, read-only/executable .text RVA, and out-of-image RVA
            Action zeroRva = () => _ = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(image, [0u], static _ => { });
            zeroRva.Should().Throw<ArgumentOutOfRangeException>();

            Action execRva = () => _ = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(image, [(uint)(TextRva + 0x10)], static _ => { });
            execRva.Should().Throw<InvalidOperationException>();

            Action oobRva = () => _ = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(image, [0x9000u], static _ => { });
            oobRva.Should().Throw<BadImageFormatException>();

            Action gapRva = () => _ = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(image, [0x500u], static _ => { });
            gapRva.Should().Throw<BadImageFormatException>();

            // InstallShlwapiWideStringShimsAtBase argument & placeholder checks
            Action zeroBase = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(IntPtr.Zero, 0x2000u, 0x2010u, 0x2020u);
            zeroBase.Should().Throw<ArgumentException>();
            Action zeroCpy = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(image, 0u, 0x2010u, 0x2020u);
            zeroCpy.Should().Throw<ArgumentOutOfRangeException>();
            Action zeroCat = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(image, 0x2000u, 0u, 0x2020u);
            zeroCat.Should().Throw<ArgumentOutOfRangeException>();
            Action zeroPlaceholder = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(image, 0x2000u, 0x2010u, 0u);
            zeroPlaceholder.Should().Throw<ArgumentOutOfRangeException>();

            // Null placeholder slot throws InvalidOperationException
            Marshal.WriteIntPtr(image, DataRva + 0x40, IntPtr.Zero);
            Action nullPlaceholderVal = () => ComModuleMemoryHelper.InstallShlwapiWideStringShimsAtBase(
                image,
                (uint)(DataRva + 0x50),
                (uint)(DataRva + 0x60),
                (uint)(DataRva + 0x40));
            nullPlaceholderVal.Should().Throw<InvalidOperationException>();

            // ValidateVb6ScratchArguments via ResetVb6ApartmentScratchRangesAtBase
            var validRange = new ComModuleMemoryRange((uint)(DataRva + 0x100), 16);
            Action vbZeroBase = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                IntPtr.Zero, 0x1000u, 0x2000u, 0x2010u, [validRange], requireX86Process: false, static (_, _) => IntPtr.Zero);
            vbZeroBase.Should().Throw<ArgumentException>();
            Action vbZeroHdr = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                image, 0u, 0x2000u, 0x2010u, [validRange], requireX86Process: false, static (_, _) => IntPtr.Zero);
            vbZeroHdr.Should().Throw<ArgumentOutOfRangeException>();
            Action vbZeroImp = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                image, 0x1000u, 0u, 0x2010u, [validRange], requireX86Process: false, static (_, _) => IntPtr.Zero);
            vbZeroImp.Should().Throw<ArgumentOutOfRangeException>();
            Action vbZeroKey = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                image, 0x1000u, 0x2000u, 0u, [validRange], requireX86Process: false, static (_, _) => IntPtr.Zero);
            vbZeroKey.Should().Throw<ArgumentOutOfRangeException>();
            Action vbEmptyRanges = () => _ = ComModuleMemoryHelper.ResetVb6ApartmentScratchRangesAtBase(
                image, 0x1000u, 0x2000u, 0x2010u, [], requireX86Process: false, static (_, _) => IntPtr.Zero);
            vbEmptyRanges.Should().Throw<ArgumentException>();

            // RedirectVb6DeclareCacheSlotAtBase throws PlatformNotSupportedException on 64-bit processes
            if (IntPtr.Size == 8)
            {
                Action redirectX64 = () => _ = ComModuleMemoryHelper.RedirectVb6DeclareCacheSlotAtBase(
                    image, (uint)(DataRva + 0x10), "foo.dll", (uint)(DataRva + 0x20), "Bar", (uint)(TextRva + 0x10), (IntPtr)0x1234);
                redirectX64.Should().Throw<PlatformNotSupportedException>();
            }
        }
        finally
        {
            Marshal.FreeHGlobal(image);
        }

        // Corrupted PE headers trigger BadImageFormatException branches in InspectMappedModuleLayout
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt16(ptr, 0, 0x0000));
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt32(ptr, 0x3C, 4));
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt32(ptr, PeHeaderOffset, 0x00000000));
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt16(ptr, PeHeaderOffset + 4 + 2, 0));
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt16(ptr, PeHeaderOffset + 4 + 16, 16));
        AssertCorruptedPeRejected(static ptr => Marshal.WriteInt16(ptr, PeHeaderOffset + 4 + 20, 0x1234));
    }

    private static void AssertCorruptedPeRejected(Action<IntPtr> corrupt)
    {
        var image = AllocateSyntheticPeImage(isPe32Plus: IntPtr.Size == 8);
        try
        {
            corrupt(image);
            Action act = () => _ = ComModuleMemoryHelper.ReleaseStaticInterfaceSlotsAtBase(
                image,
                [(uint)(DataRva + 0x10)],
                static _ => { });
            act.Should().Throw<BadImageFormatException>();
        }
        finally
        {
            Marshal.FreeHGlobal(image);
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

        Marshal.WriteInt16(basePtr, 0, 0x5A4D);
        Marshal.WriteInt32(basePtr, 0x3C, PeHeaderOffset);
        Marshal.WriteInt32(basePtr, PeHeaderOffset, 0x00004550);

        const int coffOffset = PeHeaderOffset + 4;
        Marshal.WriteInt16(basePtr, coffOffset + 2, 2);
        var optHeaderSize = isPe32Plus ? (short)0xF0 : (short)0xE0;
        Marshal.WriteInt16(basePtr, coffOffset + 16, optHeaderSize);

        const int optOffset = coffOffset + 20;
        Marshal.WriteInt16(basePtr, optOffset, isPe32Plus ? (short)0x020B : (short)0x010B);
        Marshal.WriteInt32(basePtr, optOffset + 56, ImageSize);
        Marshal.WriteInt32(basePtr, optOffset + 60, SizeOfHeaders);

        var sec0 = optOffset + optHeaderSize;
        Marshal.WriteInt32(basePtr, sec0 + 8, 0x1000);
        Marshal.WriteInt32(basePtr, sec0 + 12, TextRva);
        Marshal.WriteInt32(basePtr, sec0 + 16, 0x1000);
        Marshal.WriteInt32(basePtr, sec0 + 36, 0x60000020);

        var sec1 = sec0 + 40;
        Marshal.WriteInt32(basePtr, sec1 + 8, 0x1000);
        Marshal.WriteInt32(basePtr, sec1 + 12, DataRva);
        Marshal.WriteInt32(basePtr, sec1 + 16, 0x1000);
        Marshal.WriteInt32(basePtr, sec1 + 36, unchecked((int)0xC0000040));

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
