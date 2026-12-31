using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

[Trait("Category", "Native")]
public class NativeCallbackLifecycleTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int TokenCallbackDelegate(
        nint token,
        int eventCode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int InvokeTokenCallbackDelegate(
        nint callback,
        nint token,
        int eventCode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint DelayedCbStartDelegate(
        nint callback,
        nint token,
        int eventCode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DelayedCbReleaseDelegate(nint job);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DelayedCbJoinDelegate(
        nint job,
        out int result);

    [Fact]
    public void ExceptionBoundary_CapturesFirstExceptionWithStackTrace_AndReturnsNativeFallback()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var invokeNative = library.GetUnmanagedFunction<InvokeTokenCallbackDelegate>("fixture_invoke_token_callback")!;

        var boundary = new NativeCallbackExceptionBoundary();
        int Handler(
            nint token,
            int code)
        {
            _ = token;
            return boundary.Invoke(
                code,
                static c =>
                {
                    if (c == 1)
                    {
                        throw new InvalidOperationException("first-callback-fault");
                    }

                    if (c == 2)
                    {
                        throw new ArgumentException("second-callback-fault", nameof(c));
                    }

                    return c * 10;
                },
                fallbackResult: -999);
        }

        TokenCallbackDelegate callback = Handler;
        using var pin = UnmanagedLibrary.PinConcreteDelegate(callback);

        invokeNative(pin.Ptr, 0, 5).Should().Be(50);
        boundary.HasException.Should().BeFalse();

        invokeNative(pin.Ptr, 0, 1).Should().Be(-999);
        invokeNative(pin.Ptr, 0, 2).Should().Be(-999);
        boundary.HasException.Should().BeTrue();
        boundary.CapturedException.Should().BeOfType<InvalidOperationException>();

        Action rethrow = boundary.ThrowIfFaulted;
        rethrow.Should().Throw<InvalidOperationException>().WithMessage("first-callback-fault");

        boundary.Reset();
        boundary.HasException.Should().BeFalse();
        boundary.ThrowIfFaulted();
    }

    [Fact]
    public void StateSlot_SupportsReentrantNestedCallbacks_WithDeterministicRestoreInFinally()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var invokeNative = library.GetUnmanagedFunction<InvokeTokenCallbackDelegate>("fixture_invoke_token_callback")!;

        using var slot = new NativeCallbackStateSlot<string>();
        slot.HasCurrent.Should().BeFalse();
        slot.TryGetCurrent(out _).Should().BeFalse();

        var trace = new List<string>();
        var boundary = new NativeCallbackExceptionBoundary();
        nint callbackPtr = 0;

        int ReentrantHandler(
            nint token,
            int depth)
        {
            _ = token;
            return boundary.Invoke(
                depth,
                d =>
                {
                    trace.Add($"enter:{d.ToString(CultureInfo.InvariantCulture)}:{slot.Current}");
                    if (d == 1)
                    {
                        using (var inner = slot.Push("level-2"))
                        {
                            inner.IsActive.Should().BeTrue();
                            _ = invokeNative(callbackPtr, 0, 2);
                            trace.Add($"after-deep:{slot.Current}");
                        }

                        trace.Add($"after-inner:{slot.Current}");
                    }
                    else if (d == 2)
                    {
                        using var deep = slot.Push("level-3");
                        trace.Add($"deep:{slot.Current}");
                        throw new InvalidOperationException("inner-reentrant-fault");
                    }

                    return d;
                },
                fallbackResult: -1);
        }

        TokenCallbackDelegate callback = ReentrantHandler;
        using var pin = UnmanagedLibrary.PinConcreteDelegate(callback);
        callbackPtr = pin.Ptr;

        using (var outer = slot.Push("level-1"))
        {
            invokeNative(callbackPtr, 0, 1).Should().Be(1);
            slot.Current.Should().Be("level-1");
        }

        slot.HasCurrent.Should().BeFalse();
        trace.Should().Equal("enter:1:level-1", "enter:2:level-2", "deep:level-3", "after-deep:level-2", "after-inner:level-1");
        Action checkFault = boundary.ThrowIfFaulted;
        checkFault.Should().Throw<InvalidOperationException>().WithMessage("inner-reentrant-fault");
    }

    [Fact]
    public void StateSlot_RecycledSlotIndex_IsolatesGenerationsAndIgnoresDisposedScopeRestore()
    {
        var slot1 = new NativeCallbackStateSlot<string>();
        using var scope1 = slot1.Push("slot1-state");
        slot1.Current.Should().Be("slot1-state");
#pragma warning disable IDISP016, IDISP017 // Test intentionally verifies behavior after mid-scope Dispose.
        slot1.Dispose();

        slot1.TryGetCurrent(out _).Should().BeFalse();
        Action readCurrent = () => _ = slot1.Current;
        readCurrent.Should().Throw<ObjectDisposedException>();
        Action readHasCurrent = () => _ = slot1.HasCurrent;
        readHasCurrent.Should().Throw<ObjectDisposedException>();
        Action pushAfterDispose = () =>
        {
            using var ignored = slot1.Push("nope");
        };
        pushAfterDispose.Should().Throw<ObjectDisposedException>();
#pragma warning restore IDISP016, IDISP017

        // Reusing the freed slot index while scope1 is still unwinding must stay isolated.
        using var slot2 = new NativeCallbackStateSlot<string>();
        slot2.HasCurrent.Should().BeFalse();
        using var scope2 = slot2.Push("slot2-state");
        slot2.Current.Should().Be("slot2-state");

        // Disposing scope1 must not clobber slot2's active state on the recycled index.
        scope1.Dispose();
        slot2.Current.Should().Be("slot2-state");
    }

    [Fact]
    public async Task TokenTable_ImmediateCallbackAndImmediateRejection_MaintainExactOwnerAndRecycleAccountingAsync()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var invokeNative = library.GetUnmanagedFunction<InvokeTokenCallbackDelegate>("fixture_invoke_token_callback")!;

        var recycledNames = new ConcurrentQueue<string>();
        var table = new NativeCallbackTokenTable<DeliveryOperationState>(
            initialCapacity: 2,
            onRecycled: state => recycledNames.Enqueue(state.Name));

        int DeliveryHandler(
            nint rawToken,
            int code)
        {
            return HandleDeliveryCallback(table, rawToken, code);
        }

        TokenCallbackDelegate callback = DeliveryHandler;
        using var pin = UnmanagedLibrary.PinConcreteDelegate(callback);

        // 1. Callback arrives BEFORE submission returns (initialOwnerCount: 2 = submit + native)
        var opImmediate = new DeliveryOperationState("op-immediate");
        var tokenImmediate = table.Register(opImmediate, initialOwnerCount: 2);
        invokeNative(pin.Ptr, tokenImmediate.Value, 100).Should().Be(1);
        table.ActiveCount.Should().Be(1);
        table.TotalRecycledCount.Should().Be(0);

        table.Release(tokenImmediate).Should().BeTrue();
        table.ActiveCount.Should().Be(0);
        table.TotalRecycledCount.Should().Be(1);
        (await WaitForOperationAsync(opImmediate)).Should().Be(100);
        opImmediate.ManagedOutcomeCount.Should().Be(1);

        // 2. Immediate native rejection -> ReleaseAll recycles immediately and rejects late callbacks
        var opRejected = new DeliveryOperationState("op-rejected");
        var tokenRejected = table.Register(opRejected, initialOwnerCount: 2);
        table.ReleaseAll(tokenRejected).Should().BeTrue();
        invokeNative(pin.Ptr, tokenRejected.Value, 500).Should().Be(-2);

        table.ActiveCount.Should().Be(0);
        table.TotalRecycledCount.Should().Be(2);
        table.StaleLookupCount.Should().Be(1);
        recycledNames.Should().Equal("op-immediate", "op-rejected");
    }

    [Fact]
    public async Task TokenTable_CanceledAcceptedOperation_PreservesIdentityAcrossConcurrentRequestGcAndDuplicateDeliveryAsync()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var invokeNative = library.GetUnmanagedFunction<InvokeTokenCallbackDelegate>("fixture_invoke_token_callback")!;
        var delayedStart = library.GetUnmanagedFunction<DelayedCbStartDelegate>("fixture_delayed_cb_start")!;
        var delayedRelease = library.GetUnmanagedFunction<DelayedCbReleaseDelegate>("fixture_delayed_cb_release")!;
        var delayedJoin = library.GetUnmanagedFunction<DelayedCbJoinDelegate>("fixture_delayed_cb_join")!;

        var recycledNames = new ConcurrentQueue<string>();
        var table = new NativeCallbackTokenTable<DeliveryOperationState>(
            initialCapacity: 2,
            onRecycled: state => recycledNames.Enqueue(state.Name));

        int DeliveryHandler(
            nint rawToken,
            int code) => HandleDeliveryCallback(table, rawToken, code);

        TokenCallbackDelegate callback = DeliveryHandler;
        using var pin = UnmanagedLibrary.PinConcreteDelegate(callback);

        var opA = new DeliveryOperationState("op-A");
        var tokenA = table.Register(opA, initialOwnerCount: 2);
        var delayedJobA = delayedStart(pin.Ptr, tokenA.Value, 200);
        table.Release(tokenA).Should().BeTrue();

        opA.TryCancel().Should().BeTrue();
        opA.ManagedOutcomeCount.Should().Be(1);

        var opB = new DeliveryOperationState("op-B");
        var tokenB = table.Register(opB, initialOwnerCount: 1);
        tokenB.Should().NotBe(tokenA);
        table.ActiveCount.Should().Be(2);

        ForceFullGc();

        delayedRelease(delayedJobA);
        delayedJoin(delayedJobA, out var nativeResultA).Should().Be(1);
        nativeResultA.Should().Be(1);
        opA.NativeDeliveryCount.Should().Be(1);
        opA.ManagedOutcomeCount.Should().Be(1);

        var opC = new DeliveryOperationState("op-C");
        var tokenC = table.Register(opC, initialOwnerCount: 1);
        tokenC.Should().NotBe(tokenA);
        invokeNative(pin.Ptr, tokenA.Value, 999).Should().Be(-2);
        opC.NativeDeliveryCount.Should().Be(0);

        invokeNative(pin.Ptr, tokenB.Value, 300).Should().Be(1);
        invokeNative(pin.Ptr, tokenC.Value, 400).Should().Be(1);

        (await WaitForOperationAsync(opB)).Should().Be(300);
        (await WaitForOperationAsync(opC)).Should().Be(400);
        table.ActiveCount.Should().Be(0);
        table.InFlightCallbackCount.Should().Be(0);
        table.TotalRecycledCount.Should().Be(3);
        recycledNames.Should().HaveCount(3);
    }

    [Fact]
    public async Task ShutdownCoordinator_DrainsSubmissionsServicesCallbacksThroughClose_AndHandlesPollThreadReentrantShutdownAsync()
    {
        var coordinator = new NativeCallbackShutdownCoordinator();
        using var root = new TrackingDisposableRoot();
        coordinator.AddDisposableRoot(root);
        coordinator.AddManagedRoot(new object());

        var events = new ConcurrentQueue<string>();

        coordinator.TryEnterSubmission(out var sub1).Should().BeTrue();
        coordinator.IncrementPendingOperations();

        Task<NativeShutdownResult> shutdownTask;
        using (var pollScope = coordinator.EnterPollThread())
        {
            pollScope.IsActive.Should().BeTrue();
            coordinator.IsCurrentThreadPollOrCallbackThread.Should().BeTrue();

            Action syncFromPoll = () => _ = coordinator.Shutdown(TimeSpan.FromSeconds(5));
            syncFromPoll.Should().Throw<InvalidOperationException>();

            shutdownTask = coordinator.RequestShutdownAsync(
                TimeSpan.FromSeconds(10),
                onNativeClose: () =>
                {
                    events.Enqueue("close-start");
                    root.IsDisposed.Should().BeFalse();

                    coordinator.TryEnterCallback(out var flushCb).Should().BeTrue();
                    using (flushCb)
                    {
                        events.Enqueue("flush-callback");
                        coordinator.DecrementPendingOperations();
                    }

                    events.Enqueue("close-end");
                },
                onQuiescedReleaseRoots: () => events.Enqueue("roots-released"));

            coordinator.State.Should().Be(NativeShutdownState.Draining);
            coordinator.TryEnterSubmission(out _).Should().BeFalse();

            coordinator.TryEnterCallback(out var drainCb).Should().BeTrue();
            drainCb.Dispose();

            sub1.Dispose();
        }

        var result = await WaitForResultAsync(shutdownTask);
        result.IsQuiesced.Should().BeTrue();
        result.TimedOut.Should().BeFalse();
        result.RootsReleased.Should().BeTrue();
        result.RemainingSubmissions.Should().Be(0);
        result.RemainingCallbacks.Should().Be(0);
        result.RemainingOperations.Should().Be(0);
        root.DisposeCount.Should().Be(1);
        coordinator.RetainedRootCount.Should().Be(0);
        coordinator.TryEnterCallback(out _).Should().BeFalse();
        events.Should().Equal("close-start", "flush-callback", "close-end", "roots-released");
    }

    [Fact]
    public void ShutdownCoordinator_TimeoutWithDelayedNativeThread_ReportsUnresolvedWorkAndRetainsRoots()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var delayedStart = library.GetUnmanagedFunction<DelayedCbStartDelegate>("fixture_delayed_cb_start")!;
        var delayedRelease = library.GetUnmanagedFunction<DelayedCbReleaseDelegate>("fixture_delayed_cb_release")!;
        var delayedJoin = library.GetUnmanagedFunction<DelayedCbJoinDelegate>("fixture_delayed_cb_join")!;

        var coordinator = new NativeCallbackShutdownCoordinator();
        using var root = new TrackingDisposableRoot();
        coordinator.AddDisposableRoot(root);

        var callbackRanAfterTimeout = 0;
        int DelayedHandler(
            nint token,
            int code)
        {
            _ = token;
            root.IsDisposed.Should().BeFalse();
            coordinator.TryEnterCallback(out var cbScope).Should().BeTrue();
            using (cbScope)
            {
                Interlocked.Exchange(ref callbackRanAfterTimeout, code);
                coordinator.DecrementPendingOperations();
                return code + 1;
            }
        }

        TokenCallbackDelegate delayedCallback = DelayedHandler;
        using var pin = UnmanagedLibrary.PinConcreteDelegate(delayedCallback);
        coordinator.IncrementPendingOperations();
        var job = delayedStart(pin.Ptr, 0, 77);

        try
        {
            var result = coordinator.Shutdown(
                timeout: TimeSpan.FromMilliseconds(40),
                onQuiescedReleaseRoots: () => throw new InvalidOperationException("Must not release roots on timeout."));

            result.TimedOut.Should().BeTrue();
            result.IsQuiesced.Should().BeFalse();
            result.RootsReleased.Should().BeFalse();
            result.RemainingOperations.Should().Be(1);
            root.IsDisposed.Should().BeFalse();
            coordinator.RetainedRootCount.Should().Be(1);
        }
        finally
        {
            delayedRelease(job);
            delayedJoin(job, out var nativeReturn).Should().Be(1);
            nativeReturn.Should().Be(78);
            Volatile.Read(ref callbackRanAfterTimeout).Should().Be(77);
        }
    }

    private static int HandleDeliveryCallback(
        NativeCallbackTokenTable<DeliveryOperationState> table,
        nint rawToken,
        int code)
    {
        var token = NativeCallbackToken.FromIntPtr(rawToken);
        if (!table.TryEnterCallback(token, out var lease))
        {
            return -2;
        }

        using (lease)
        {
            _ = lease.State.TryCompleteSuccess(code);
            lease.ReleaseOwner().Should().BeTrue();
            table.ActiveCount.Should().BePositive();
            return 1;
        }
    }

    private static void ForceFullGc()
    {
#pragma warning disable S1215 // Test explicitly forces GC to verify callback roots survive garbage collection across native threads.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
#pragma warning restore S1215
    }

    private static Task<int> WaitForOperationAsync(DeliveryOperationState state)
    {
#pragma warning disable VSTHRD003 // Test helper awaits externally completed TaskCompletionSource with a bounded timeout.
        return WaitForResultAsync(state.Completion.Task);
#pragma warning restore VSTHRD003
    }

    private static async Task<T> WaitForResultAsync<T>(Task<T> task)
    {
#pragma warning disable VSTHRD003 // Test awaits completion of an externally triggered async operation with a bounded timeout.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(Xunit.TestContext.Current.CancellationToken);
        var delayTask = Task.Delay(TimeSpan.FromSeconds(15), timeoutCts.Token);
        try
        {
            _ = await Task.WhenAny(task, delayTask);
            task.IsCompleted.Should().BeTrue("the awaited operation should complete before the test timeout");
            return await task;
        }
        finally
        {
#if NET10_0_OR_GREATER
            await timeoutCts.CancelAsync();
#else
            timeoutCts.Cancel();
#endif
        }
#pragma warning restore VSTHRD003
    }
}
