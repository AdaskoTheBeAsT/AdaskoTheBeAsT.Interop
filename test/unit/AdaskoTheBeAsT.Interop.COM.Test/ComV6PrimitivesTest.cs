using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.COM.Test;

#pragma warning disable SA1121 // Use built-in type alias
#pragma warning disable CA2000, CC0031, IDISP001, IDISP007, IDISP016, IDISP017 // Tests explicitly verify lease disposal, double-dispose idempotency, and internal helpers.
#pragma warning disable MA0051 // Comprehensive COM v6 primitive scenarios.
#pragma warning disable SCS0018, SEC0116 // Controlled system directory and test temp paths.
public class ComV6PrimitivesTest
{
    [Fact]
    public void NanoServerOptions_IsNanoServerHost_MatchesSystemWin32uPresence()
    {
        var expected = !File.Exists(Path.Combine(Environment.SystemDirectory, "win32u.dll"));
        NanoServerOptions.IsNanoServerHost.Should().Be(expected);
    }

    [Fact]
    public void ComRuntime_FinalReleaseAndTryFinalRelease_HandleNullManagedAndRealComRcws()
    {
        ComRuntime.TryFinalRelease(comObject: null).Should().BeFalse();
        ComRuntime.TryFinalRelease(new object()).Should().BeFalse();
        ComRuntime.TryFinalRelease("managed").Should().BeFalse();
        ComRuntime.FinalRelease(comObject: null);
        ComRuntime.FinalRelease(new object());

        var (workerDir, dllPath, manifestPath) = ProbeNativeInterop.CreateIsolatedProbeWorker("com_runtime_rcw");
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

                var created = lease.ActivationScope.CreateInstance<ProbeNativeInterop.IProbeAlpha>(
                    ProbeNativeInterop.AlphaClsid,
                    trackObject: false);
                created.Success.Should().BeTrue();
                created.Value.Should().NotBeNull();

                ComRuntime.TryFinalRelease(created.Value).Should().BeTrue();
            });
        }
        finally
        {
            ProbeNativeInterop.CleanupIsolatedProbeWorker(workerDir);
        }
    }

    [Fact]
    public void ComStaRuntimeLease_ActivateCore_EnforcesOrderingIdempotencyWrongThreadAndRollback()
    {
        var events = new List<string>();
        var fakeScope = new FakeComActivationScope(
            isUsingNanoServerFallback: true,
            onDispose: () => events.Add("scope.dispose"));

        var lease = ComStaRuntimeLease.ActivateCore(
            initializeOle: true,
            beforeActivate: () => events.Add("beforeActivate"),
            activateScope: () =>
            {
                events.Add("activate");
                return new ComCreateResult<IComActivationScope> { Success = true, Value = fakeScope };
            },
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => true,
                ensureStaThreadWarmed: () => events.Add("warm"),
                initializeComSta: () =>
                {
                    events.Add("coInit");
                    return NativeMethods.S_OK;
                },
                uninitializeCom: () => events.Add("coUninit"),
                initializeOleWithFallbackSelection: () =>
                {
                    events.Add("oleInit");
                    return () => events.Add("oleUninit");
                },
                getCurrentNativeThreadId: () => 42u));

        lease.IsStaInitialized.Should().BeTrue();
        lease.IsOleInitialized.Should().BeTrue();
        lease.IsUsingNanoServerFallback.Should().BeTrue();
        lease.IsDisposed.Should().BeFalse();
        lease.ActivationScope.Should().BeSameAs(fakeScope);
        events.Should().Equal("warm", "coInit", "oleInit", "beforeActivate", "activate");

        // Wrong-thread disposal throws and does not dispose the lease
        Exception? crossThreadFailure = null;
        var otherThread = new Thread(() =>
        {
            try
            {
                lease.Dispose();
            }
            catch (Exception ex)
            {
                crossThreadFailure = ex;
            }
        });
        otherThread.Start();
        otherThread.Join();
        crossThreadFailure.Should().BeOfType<InvalidOperationException>();
        lease.IsDisposed.Should().BeFalse();

        // Owning-thread dispose runs reverse order and is idempotent
        lease.Dispose();
        lease.Dispose();
        lease.IsDisposed.Should().BeTrue();
        events.Should().Equal("warm", "coInit", "oleInit", "beforeActivate", "activate", "scope.dispose", "oleUninit", "coUninit");

        Action accessAfterDispose = () => _ = lease.ActivationScope;
        accessAfterDispose.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void ComStaRuntimeLease_ActivateCore_RollsBackOnBeforeActivateAndActivationFailures_AndSkipsComOnNonSta()
    {
        // Rollback when beforeActivate throws
        var rollbackEvents = new List<string>();
        Action beforeThrows = () => _ = ComStaRuntimeLease.ActivateCore(
            initializeOle: true,
            beforeActivate: () => throw new InvalidOperationException("preload failed"),
            activateScope: () => throw new InvalidOperationException("should not run"),
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => true,
                ensureStaThreadWarmed: () => rollbackEvents.Add("warm"),
                initializeComSta: () =>
                {
                    rollbackEvents.Add("coInit");
                    return NativeMethods.S_OK;
                },
                uninitializeCom: () => rollbackEvents.Add("coUninit"),
                initializeOleWithFallbackSelection: () =>
                {
                    rollbackEvents.Add("oleInit");
                    return () => rollbackEvents.Add("oleUninit");
                },
                getCurrentNativeThreadId: () => 1u));

        beforeThrows.Should().Throw<InvalidOperationException>().WithMessage("preload failed");
        rollbackEvents.Should().Equal("warm", "coInit", "oleInit", "oleUninit", "coUninit");

        // Rollback when Executor.Activate returns Success=false
        var actFailEvents = new List<string>();
        Action actFails = () => _ = ComStaRuntimeLease.ActivateCore(
            initializeOle: false,
            beforeActivate: null,
            activateScope: () => new ComCreateResult<IComActivationScope>
            {
                Success = false,
                Exception = new FileNotFoundException("missing manifest"),
            },
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => true,
                ensureStaThreadWarmed: () => { },
                initializeComSta: () =>
                {
                    actFailEvents.Add("coInit");
                    return NativeMethods.S_OK;
                },
                uninitializeCom: () => actFailEvents.Add("coUninit"),
                initializeOleWithFallbackSelection: () => throw new InvalidOperationException("ole disabled"),
                getCurrentNativeThreadId: () => 1u));

        actFails.Should().Throw<FileNotFoundException>().WithMessage("missing manifest");
        actFailEvents.Should().Equal("coInit", "coUninit");

        // RPC_E_CHANGED_MODE throws InvalidOperationException wrapping COMException without CoUninitialize
        var uninitCalled = false;
        Action changedMode = () => _ = ComStaRuntimeLease.ActivateCore(
            initializeOle: true,
            beforeActivate: null,
            activateScope: () => new ComCreateResult<IComActivationScope> { Success = true, Value = new FakeComActivationScope() },
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => true,
                ensureStaThreadWarmed: () => { },
                initializeComSta: () => NativeMethods.RPC_E_CHANGED_MODE,
                uninitializeCom: () => uninitCalled = true,
                initializeOleWithFallbackSelection: () => () => { },
                getCurrentNativeThreadId: () => 1u));
        changedMode.Should().Throw<InvalidOperationException>().WithInnerException<COMException>();
        uninitCalled.Should().BeFalse();

        // Non-STA thread skips CoInit and OleInit
        var mtaEvents = new List<string>();
        using (var mtaLease = ComStaRuntimeLease.ActivateCore(
            initializeOle: true,
            beforeActivate: () => mtaEvents.Add("before"),
            activateScope: () => new ComCreateResult<IComActivationScope>
            {
                Success = true,
                Value = new FakeComActivationScope(onDispose: () => mtaEvents.Add("scope.dispose")),
            },
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => false,
                ensureStaThreadWarmed: () => mtaEvents.Add("warm"),
                initializeComSta: () =>
                {
                    mtaEvents.Add("coInit");
                    return 0;
                },
                uninitializeCom: () => mtaEvents.Add("coUninit"),
                initializeOleWithFallbackSelection: () =>
                {
                    mtaEvents.Add("oleInit");
                    return () => mtaEvents.Add("oleUninit");
                },
                getCurrentNativeThreadId: () => 7u)))
        {
            mtaLease.IsStaInitialized.Should().BeFalse();
            mtaLease.IsOleInitialized.Should().BeFalse();
        }

        mtaEvents.Should().Equal("before", "scope.dispose");

        // Scope Dispose failure still tears down OLE & COM and rethrows primary exception
        var disposeErrEvents = new List<string>();
        var failingScopeLease = ComStaRuntimeLease.ActivateCore(
            initializeOle: true,
            beforeActivate: null,
            activateScope: () => new ComCreateResult<IComActivationScope>
            {
                Success = true,
                Value = new FakeComActivationScope(onDispose: () => throw new InvalidOperationException("scope boom")),
            },
            new ComStaRuntimeHooks(
                isCurrentThreadSta: () => true,
                ensureStaThreadWarmed: () => { },
                initializeComSta: () => NativeMethods.S_OK,
                uninitializeCom: () => disposeErrEvents.Add("coUninit"),
                initializeOleWithFallbackSelection: () => () => disposeErrEvents.Add("oleUninit"),
                getCurrentNativeThreadId: () => 9u));

        Action disposeFailing = () => failingScopeLease.Dispose();
        disposeFailing.Should().Throw<InvalidOperationException>().WithMessage("scope boom");
        disposeErrEvents.Should().Equal("oleUninit", "coUninit");
    }

    [Fact]
    public void ComStaRuntimeLease_RealStaActivation_RunsBeforeActivateAndDeactivatesCleanly()
    {
        var (workerDir, dllPath, manifestPath) = ProbeNativeInterop.CreateIsolatedProbeWorker("sta_lease_real");
        try
        {
            RunOnStaThread(() =>
            {
                var beforeRan = false;
                using var lease = ComStaRuntimeLease.Activate(
                    dllPath,
                    manifestPath,
                    new ComActivationOptions
                    {
                        PreloadModules = true,
                        UnloadModulesOnDeactivate = true,
                        PumpPendingMessages = true,
                    },
                    initializeOle: true,
                    beforeActivate: () => beforeRan = true);

                beforeRan.Should().BeTrue();
                lease.IsStaInitialized.Should().BeTrue();
                lease.IsOleInitialized.Should().BeTrue();
                lease.ActivationScope.LoadedModuleHandles.Should().NotBeEmpty();

                var created = lease.ActivationScope.CreateInstance<ProbeNativeInterop.IProbeAlpha>(
                    ProbeNativeInterop.AlphaClsid);
                created.Success.Should().BeTrue();
                created.Value!.ComputeAlpha(21, out var result).Should().Be(0);
                result.Should().BePositive();
            });
        }
        finally
        {
            ProbeNativeInterop.CleanupIsolatedProbeWorker(workerDir);
        }
    }

    [Fact]
    public void ComModuleQuirks_ReleaseStaticInterfaceSlots_AndRedirectVb6_ValidateProtectedModulesAndReleaseWritableSlot()
    {
        // Reject zero handle and protected kernel32.dll
        Action zeroHandle = () => _ = ComModuleQuirks.ReleaseStaticInterfaceSlots(IntPtr.Zero, [0x1000u]);
        zeroHandle.Should().Throw<ArgumentException>();

        var kernel32 = NativeMethods.GetModuleHandleW("kernel32.dll");
        kernel32.Should().NotBe(IntPtr.Zero);
        Action protectedModule = () => _ = ComModuleQuirks.ReleaseStaticInterfaceSlots(kernel32, [0x1000u]);
        protectedModule.Should().Throw<InvalidOperationException>();

        Action protectedVb6 = () => _ = ComModuleQuirks.RedirectVb6DeclareCacheSlot(
            kernel32,
            0x1000u,
            "odbccp32.dll",
            0x1020u,
            "SQLConfigDataSource",
            0x1040u,
            new IntPtr(0x1234));
        protectedVb6.Should().Throw<InvalidOperationException>();

        // Verify ReleaseStaticInterfaceSlots on an isolated loaded COM probe DLL's writable .data section
        var (workerDir, dllPath, _) = ProbeNativeInterop.CreateIsolatedProbeWorker("quirks_slots");
        var handle = NativeMethods.LoadLibraryEx(dllPath, IntPtr.Zero, NativeMethods.LOAD_LIBRARY_SEARCH_DLL_AND_DEFAULT_DIRS);
        try
        {
            handle.Should().NotBe(IntPtr.Zero);
            var writableRva = FindFirstWritableNonExecSectionRva(handle);
            writableRva.Should().BeGreaterThan(0u);

            var slotPtr = IntPtr.Size == 8
                ? new IntPtr(handle.ToInt64() + writableRva)
                : new IntPtr(unchecked((int)((uint)handle.ToInt32() + writableRva)));

            var savedOriginal = Marshal.ReadIntPtr(slotPtr);
            var fakeComUnk = Marshal.GetIUnknownForObject(new object());
            try
            {
                // Write a real IUnknown* into the writable slot and verify ReleaseStaticInterfaceSlots clears and releases it
                Marshal.WriteIntPtr(slotPtr, fakeComUnk);
                ComModuleQuirks.ReleaseStaticInterfaceSlots(handle, [writableRva]).Should().Be(1);
                Marshal.ReadIntPtr(slotPtr).Should().Be(IntPtr.Zero);

                // Already zero slot returns 0
#if NET10_0_OR_GREATER
                ReadOnlySpan<uint> spanRvas = [writableRva];
                ComModuleQuirks.ReleaseStaticInterfaceSlots(handle, spanRvas).Should().Be(0);
#else
                ComModuleQuirks.ReleaseStaticInterfaceSlots(handle, [writableRva]).Should().Be(0);
#endif
            }
            finally
            {
                Marshal.WriteIntPtr(slotPtr, savedOriginal);
            }
        }
        finally
        {
            if (handle != IntPtr.Zero)
            {
                _ = NativeMethods.FreeLibrary(handle);
            }

            ProbeNativeInterop.CleanupIsolatedProbeWorker(workerDir);
        }
    }

    private static uint FindFirstWritableNonExecSectionRva(IntPtr moduleBase)
    {
        var eLfanew = Marshal.ReadInt32(moduleBase, 0x3C);
        var coffOffset = eLfanew + 4;
        var sectionCount = unchecked((ushort)Marshal.ReadInt16(moduleBase, coffOffset + 2));
        var optHeaderSize = unchecked((ushort)Marshal.ReadInt16(moduleBase, coffOffset + 16));
        var sectionTableOffset = coffOffset + 20 + optHeaderSize;

        for (var i = 0; i < sectionCount; i++)
        {
            var sec = sectionTableOffset + (i * 40);
            var virtualSize = unchecked((uint)Marshal.ReadInt32(moduleBase, sec + 8));
            var virtualAddress = unchecked((uint)Marshal.ReadInt32(moduleBase, sec + 12));
            var characteristics = unchecked((uint)Marshal.ReadInt32(moduleBase, sec + 36));
            const uint memWrite = 0x80000000u;
            const uint memExec = 0x20000000u;
            if ((characteristics & memWrite) != 0
                && (characteristics & memExec) == 0
                && virtualSize >= (uint)IntPtr.Size)
            {
                return virtualAddress;
            }
        }

        return 0u;
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
