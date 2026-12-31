using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

[Trait("Category", "Native")]
public class NativeAbiAndDependentHandleTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GetAbiLayoutDelegate(out AbiLayoutStruct layout);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int CheckAbiProbeDelegate(
        in AbiProbeStruct probe,
        out ulong checksum);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint AcctCreateDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void AcctDestroyDelegate(nint ctx);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint AcctParentCreateDelegate(nint ctx);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AcctParentDestroyDelegate(
        nint ctx,
        nint parent);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint AcctChildCreateDelegate(
        nint ctx,
        nint parent);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AcctChildDestroyDelegate(
        nint ctx,
        nint child);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void AcctStatsDelegate(
        nint ctx,
        out AcctStatsStruct stats);

    [Fact]
    public void NativeAbiLayoutProbe_MatchesManagedMarshalSizeOfAndOffsetOf_OnCurrentArchitecture()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var getLayout = library.GetUnmanagedFunction<GetAbiLayoutDelegate>("fixture_get_abi_layout")!;
        var checkProbe = library.GetUnmanagedFunction<CheckAbiProbeDelegate>("fixture_check_abi_probe")!;

        getLayout(out var nativeLayout);

        nativeLayout.PointerSize.Should().Be((uint)IntPtr.Size);
        nativeLayout.SizeTSize.Should().Be((uint)UIntPtr.Size);
        nativeLayout.ProbeSize.Should().Be((uint)Marshal.SizeOf<AbiProbeStruct>());
        nativeLayout.OffsetTag.Should().Be((uint)Marshal.OffsetOf<AbiProbeStruct>(nameof(AbiProbeStruct.Tag)));
        nativeLayout.OffsetCount.Should().Be((uint)Marshal.OffsetOf<AbiProbeStruct>(nameof(AbiProbeStruct.Count)));
        nativeLayout.OffsetPtr.Should().Be((uint)Marshal.OffsetOf<AbiProbeStruct>(nameof(AbiProbeStruct.Ptr)));
        nativeLayout.OffsetLength.Should().Be((uint)Marshal.OffsetOf<AbiProbeStruct>(nameof(AbiProbeStruct.Length)));
        nativeLayout.OffsetGeneration.Should().Be((uint)Marshal.OffsetOf<AbiProbeStruct>(nameof(AbiProbeStruct.Generation)));
        nativeLayout.PairSize.Should().Be(8u);
        nativeLayout.PairOffsetFirst.Should().Be(0u);
        nativeLayout.PairOffsetSecond.Should().Be(4u);

        var probe = new AbiProbeStruct
        {
            Tag = 0x5A,
            Count = -123456,
            Ptr = (nint)0x12345678,
            Length = 98765,
            Generation = 0x0123456789ABCDEFUL,
        };

        var expectedChecksum = ((ulong)probe.Tag)
            ^ (((ulong)unchecked((uint)probe.Count)) << 8)
            ^ (IntPtr.Size == 8 ? unchecked((ulong)(long)probe.Ptr) : unchecked((uint)(int)probe.Ptr))
            ^ (((ulong)probe.Length) * 31UL)
            ^ probe.Generation;

        checkProbe(in probe, out var actualChecksum).Should().Be(1);
        actualChecksum.Should().Be(expectedChecksum);
    }

    [Fact]
    [SuppressMessage("IDisposableAnalyzers", "IDISP017", Justification = "Explicit Dispose order tests parent-before-child teardown.")]
    public void DependentSafeHandle_ParentDisposedBeforeChild_AndReverseOrder_HaveZeroLeaksAndZeroViolations()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var acctCreate = library.GetUnmanagedFunction<AcctCreateDelegate>("fixture_acct_create")!;
        var acctDestroy = library.GetUnmanagedFunction<AcctDestroyDelegate>("fixture_acct_destroy")!;
        var parentCreate = library.GetUnmanagedFunction<AcctParentCreateDelegate>("fixture_acct_parent_create")!;
        var parentDestroy = library.GetUnmanagedFunction<AcctParentDestroyDelegate>("fixture_acct_parent_destroy")!;
        var childCreate = library.GetUnmanagedFunction<AcctChildCreateDelegate>("fixture_acct_child_create")!;
        var childDestroy = library.GetUnmanagedFunction<AcctChildDestroyDelegate>("fixture_acct_child_destroy")!;
        var getStats = library.GetUnmanagedFunction<AcctStatsDelegate>("fixture_acct_stats")!;

        var ctx = acctCreate();
        try
        {
            var parent1 = new TrackedParentSafeHandle(parentCreate(ctx), h => parentDestroy(ctx, h));
            var child1 = DependentSafeHandle.Create(
                parent1,
                library,
                parentRaw => childCreate(ctx, parentRaw),
                childRaw => _ = childDestroy(ctx, childRaw),
                () => new TrackedChildSafeHandle(h => childDestroy(ctx, h)));

            parent1.Dispose();
            getStats(ctx, out var midStats);
            midStats.LiveParents.Should().Be(1);
            midStats.LiveChildren.Should().Be(1);
            midStats.Violations.Should().Be(0);

            child1.Dispose();
            AssertAccountingClean(ctx, getStats, expectedParents: 1, expectedChildren: 1);

            using (var parent2 = new TrackedParentSafeHandle(parentCreate(ctx), h => parentDestroy(ctx, h)))
            using (var child2 = DependentSafeHandle.Create(
                parent2,
                library,
                parentRaw => childCreate(ctx, parentRaw),
                childRaw => _ = childDestroy(ctx, childRaw),
                () => new TrackedChildSafeHandle(h => childDestroy(ctx, h))))
            {
                child2.IsInvalid.Should().BeFalse();
            }

            AssertAccountingClean(ctx, getStats, expectedParents: 2, expectedChildren: 2);
        }
        finally
        {
            acctDestroy(ctx);
        }
    }

    [Fact]
    public void DependentSafeHandle_FailureInjectionDuringNativeAndWrapperCreation_LeavesZeroNativeLeaks()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var acctCreate = library.GetUnmanagedFunction<AcctCreateDelegate>("fixture_acct_create")!;
        var acctDestroy = library.GetUnmanagedFunction<AcctDestroyDelegate>("fixture_acct_destroy")!;
        var parentCreate = library.GetUnmanagedFunction<AcctParentCreateDelegate>("fixture_acct_parent_create")!;
        var parentDestroy = library.GetUnmanagedFunction<AcctParentDestroyDelegate>("fixture_acct_parent_destroy")!;
        var childCreate = library.GetUnmanagedFunction<AcctChildCreateDelegate>("fixture_acct_child_create")!;
        var childDestroy = library.GetUnmanagedFunction<AcctChildDestroyDelegate>("fixture_acct_child_destroy")!;
        var getStats = library.GetUnmanagedFunction<AcctStatsDelegate>("fixture_acct_stats")!;

        var ctx = acctCreate();
        try
        {
            AssertCreateFaults(
                ctx,
                library,
                parentCreate,
                parentDestroy,
                _ => throw new InvalidOperationException("native create fault"),
                childRaw => _ = childDestroy(ctx, childRaw),
                () => new TrackedChildSafeHandle(h => childDestroy(ctx, h)));

            AssertCreateFaults(
                ctx,
                library,
                parentCreate,
                parentDestroy,
                _ => 0,
                childRaw => _ = childDestroy(ctx, childRaw),
                () => new TrackedChildSafeHandle(h => childDestroy(ctx, h)));

            AssertCreateFaults(
                ctx,
                library,
                parentCreate,
                parentDestroy,
                parentRaw => childCreate(ctx, parentRaw),
                childRaw => _ = childDestroy(ctx, childRaw),
                () => throw new InvalidOperationException("simulated wrapper fault"));

            AssertCreateFaults(
                ctx,
                library,
                parentCreate,
                parentDestroy,
                parentRaw => childCreate(ctx, parentRaw),
                childRaw => _ = childDestroy(ctx, childRaw),
                () => null!);

            AssertAccountingClean(ctx, getStats, expectedParents: 4, expectedChildren: 2);
        }
        finally
        {
            acctDestroy(ctx);
        }
    }

    [Fact]
    [SuppressMessage("IDisposableAnalyzers", "IDISP016", Justification = "Verifies disposed parent throws ObjectDisposedException.")]
    [SuppressMessage("IDisposableAnalyzers", "IDISP017", Justification = "Explicit Dispose tests disposed parent and throwing release.")]
    public void DependentSafeHandle_DisposedParentAndThrowingReleaseHandle_RemainSafeAndLeakFree()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var acctCreate = library.GetUnmanagedFunction<AcctCreateDelegate>("fixture_acct_create")!;
        var acctDestroy = library.GetUnmanagedFunction<AcctDestroyDelegate>("fixture_acct_destroy")!;
        var parentCreate = library.GetUnmanagedFunction<AcctParentCreateDelegate>("fixture_acct_parent_create")!;
        var parentDestroy = library.GetUnmanagedFunction<AcctParentDestroyDelegate>("fixture_acct_parent_destroy")!;
        var childCreate = library.GetUnmanagedFunction<AcctChildCreateDelegate>("fixture_acct_child_create")!;
        var childDestroy = library.GetUnmanagedFunction<AcctChildDestroyDelegate>("fixture_acct_child_destroy")!;
        var getStats = library.GetUnmanagedFunction<AcctStatsDelegate>("fixture_acct_stats")!;

        var ctx = acctCreate();
        try
        {
            var disposedParent = new TrackedParentSafeHandle(parentCreate(ctx), h => parentDestroy(ctx, h));
            disposedParent.Dispose();
            Action fromDisposedParent = () =>
            {
                using var child = DependentSafeHandle.Create(
                    disposedParent,
                    library,
                    parentRaw => childCreate(ctx, parentRaw),
                    childRaw => _ = childDestroy(ctx, childRaw),
                    () => new TrackedChildSafeHandle(h => childDestroy(ctx, h)));
            };
            fromDisposedParent.Should().Throw<ObjectDisposedException>();

            using (var parent = new TrackedParentSafeHandle(parentCreate(ctx), h => parentDestroy(ctx, h)))
            {
                nint childRawHandle = 0;
                using var throwingChild = DependentSafeHandle.Create(
                    parent,
                    library,
                    parentRaw =>
                    {
                        childRawHandle = childCreate(ctx, parentRaw);
                        return childRawHandle;
                    },
                    childRaw => _ = childDestroy(ctx, childRaw),
                    () => new TrackedChildSafeHandle(h => childDestroy(ctx, h), throwOnRelease: true));

                childDestroy(ctx, childRawHandle).Should().Be(1);
                Action disposeDoesNotThrow = () => throwingChild.Dispose();
                disposeDoesNotThrow.Should().NotThrow();
            }

            AssertAccountingClean(ctx, getStats, expectedParents: 2, expectedChildren: 1);
        }
        finally
        {
            acctDestroy(ctx);
        }
    }

    [Fact]
    [SuppressMessage(
        "IDisposableAnalyzers",
        "IDISP001",
        Justification = "Test intentionally aliases and disposes copied PointerLease structs to prove idempotent single release.")]
    public void UnmanagedScratchBuffer_CopiedPointerLeaseDisposesOnceAndInvalidatesSpans()
    {
        using var buffer = new UnmanagedScratchBuffer(64, zeroMemory: true);
        var lease1 = buffer.AcquirePointerLease();
        var lease2 = lease1;

        lease1.Pointer.Should().NotBe(IntPtr.Zero);
        lease2.Pointer.Should().Be(lease1.Pointer);
#if NET10_0_OR_GREATER
        lease1.GetSpan().Length.Should().Be(64);
#endif

        lease1.Dispose();
        lease1.Pointer.Should().Be(IntPtr.Zero);
        lease2.Pointer.Should().Be(IntPtr.Zero);
        lease2.Dispose();

#if NET10_0_OR_GREATER
        Action spanAfterCopyDispose = () =>
        {
            using var temp = new UnmanagedScratchBuffer(16);
            var a = temp.AcquirePointerLease();
            var b = a;
            a.Dispose();
            _ = b.GetSpan();
        };
        spanAfterCopyDispose.Should().Throw<ObjectDisposedException>();
#endif
    }

    [Fact]
    [SuppressMessage("IDisposableAnalyzers", "IDISP004", Justification = "Post-dispose AcquirePointerLease throws before returning a lease.")]
    [SuppressMessage("IDisposableAnalyzers", "IDISP016", Justification = "Verifies ObjectDisposedException after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers", "IDISP017", Justification = "Explicit Dispose races against active leases.")]
    public async Task UnmanagedScratchBuffer_DisposalRacesSafelyAgainstActivePointerLeasesAsync()
    {
        var ct = TestContext.Current.CancellationToken;

        using var raced = new UnmanagedScratchBuffer(128, zeroMemory: true);
        var remainingLeases = 4;
        var allLeasesAcquired = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var allowRelease = new ManualResetEventSlim(initialState: false);
        var tasks = new List<Task>(4);

        for (var i = 0; i < 4; i++)
        {
            var marker = (byte)(i + 1);
            tasks.Add(Task.Factory.StartNew(
                () =>
                {
                    try
                    {
                        using var lease = raced.AcquirePointerLease();
                        Marshal.WriteByte(lease.Pointer, marker, marker);
                        if (Interlocked.Decrement(ref remainingLeases) == 0)
                        {
                            _ = allLeasesAcquired.TrySetResult(result: true);
                        }

                        allowRelease.Wait(ct);
                        Marshal.ReadByte(lease.Pointer, marker).Should().Be(marker);
                    }
                    catch (Exception ex)
                    {
                        _ = allLeasesAcquired.TrySetException(ex);
                        throw;
                    }
                },
                ct,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default));
        }

        try
        {
            (await allLeasesAcquired.Task).Should().BeTrue();

            // Dispose owner while 4 leases are active: SafeHandle defers ReleaseHandle until last lease exits
            raced.Dispose();
        }
        finally
        {
            allowRelease.Set();
        }

        await Task.WhenAll(tasks);

        Action postDisposeAcquire = () => _ = raced.AcquirePointerLease();
        postDisposeAcquire.Should().Throw<ObjectDisposedException>();
    }

    private static void AssertCreateFaults(
        nint ctx,
        UnmanagedLibrary library,
        AcctParentCreateDelegate parentCreate,
        AcctParentDestroyDelegate parentDestroy,
        Func<nint, nint> createChild,
        Action<nint> destroyChild,
        Func<TrackedChildSafeHandle> createWrapper)
    {
        using var parent = new TrackedParentSafeHandle(parentCreate.Invoke(ctx), h => parentDestroy.Invoke(ctx, h));
        Action act = () =>
        {
            using var child = DependentSafeHandle.Create(parent, library, createChild, destroyChild, createWrapper);
        };
        act.Should().Throw<InvalidOperationException>();
    }

    private static void AssertAccountingClean(
        nint ctx,
        AcctStatsDelegate getStats,
        int expectedParents,
        int expectedChildren)
    {
        getStats.Invoke(ctx, out var stats);
        stats.ParentAllocs.Should().Be(expectedParents);
        stats.ParentFrees.Should().Be(expectedParents);
        stats.ChildAllocs.Should().Be(expectedChildren);
        stats.ChildFrees.Should().Be(expectedChildren);
        stats.LiveParents.Should().Be(0);
        stats.LiveChildren.Should().Be(0);
        stats.Violations.Should().Be(0);
    }
}
