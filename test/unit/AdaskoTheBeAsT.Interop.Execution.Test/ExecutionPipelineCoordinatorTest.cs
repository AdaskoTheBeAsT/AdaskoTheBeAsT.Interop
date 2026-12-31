using AwesomeAssertions;
using Xunit;

// Tests intentionally exercise invalid constructors, double-disposal, rejected TryEnter leases,
// and synchronous Dispose timeout behavior alongside async ShutdownAsync joins.
#pragma warning disable IDISP004, IDISP013, IDISP016, IDISP017, CA2000, VSTHRD003, AsyncFixer04

namespace AdaskoTheBeAsT.Interop.Execution.Test;

public sealed class ExecutionPipelineCoordinatorTest
{
    private static CancellationToken TestToken =>
#if NET10_0_OR_GREATER
        TestContext.Current.CancellationToken;
#else
        CancellationToken.None;
#endif

    [Fact]
    public void Constructor_ShouldValidateArguments()
    {
        Action invalidMode = () => _ = new ExecutionPipelineCoordinator(defaultShutdownMode: (ExecutionShutdownMode)42);
        Action invalidNegativeTimeout = () => _ = new ExecutionPipelineCoordinator(disposeTimeout: TimeSpan.FromMilliseconds(-2));
        Action invalidHugeTimeout = () => _ = new ExecutionPipelineCoordinator(disposeTimeout: TimeSpan.FromMilliseconds((double)int.MaxValue + 1d));
        Action nullDispatcher = () => _ = ExecutionPipelineCoordinator.ForDispatcher<object>(null!);

        invalidMode.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("defaultShutdownMode");
        invalidNegativeTimeout.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("disposeTimeout");
        invalidHugeTimeout.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("disposeTimeout");
        nullDispatcher.Should().Throw<ArgumentNullException>().WithParameterName("dispatcher");
    }

    [Fact]
    public async Task DrainOrder_ShouldWaitForAllLeasesBeforeInvokingOnDrainedAsync()
    {
        var drainedMode = (ExecutionShutdownMode?)null;
        var drainedCount = 0;
        var teardownStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var coordinator = new ExecutionPipelineCoordinator(
            onDrainedAsync: mode =>
            {
                Interlocked.Increment(ref drainedCount);
                drainedMode = mode;
                teardownStarted.TrySetResult(true);
                return Task.CompletedTask;
            },
            defaultShutdownMode: ExecutionShutdownMode.Drain);

        var lease1 = coordinator.Enter();
        coordinator.TryEnter(out var lease2).Should().BeTrue();
        coordinator.ActiveOperations.Should().Be(2);

        var shutdownTask = coordinator.ShutdownAsync(cancellationToken: TestToken);

        coordinator.IsShutdownRequested.Should().BeTrue();
        coordinator.IsPendingCancellationRequested.Should().BeFalse();
        coordinator.EffectiveShutdownMode.Should().Be(ExecutionShutdownMode.Drain);

        // New admissions are rejected immediately.
        coordinator.TryEnter(out var rejected).Should().BeFalse();
        rejected.Should().BeNull();
        Action enterAfterStop = () => _ = coordinator.Enter();
        enterAfterStop.Should().Throw<ObjectDisposedException>();

        // Teardown must not run while leases remain active; double-dispose of lease1 must not drop count below 1.
        lease1.Dispose();
        lease1.Dispose();
        lease1.IsDisposed.Should().BeTrue();
        coordinator.ActiveOperations.Should().Be(1);
        teardownStarted.Task.IsCompleted.Should().BeFalse();
        shutdownTask.IsCompleted.Should().BeFalse();

        lease2!.Dispose();
        await shutdownTask;

        coordinator.ActiveOperations.Should().Be(0);
        Volatile.Read(ref drainedCount).Should().Be(1);
        drainedMode.Should().Be(ExecutionShutdownMode.Drain);
    }

    [Fact]
    public async Task CancelPending_FirstCallerWinsAndSignalsPendingStagesAsync()
    {
        var observedMode = (ExecutionShutdownMode?)null;
        await using var coordinator = new ExecutionPipelineCoordinator(
            onDrainedAsync: mode =>
            {
                observedMode = mode;
                return Task.CompletedTask;
            },
            defaultShutdownMode: ExecutionShutdownMode.Drain);

        using var lease = coordinator.Enter();

        // First call selects CancelPending; second call with Drain must not change it.
        var first = coordinator.ShutdownAsync(ExecutionShutdownMode.CancelPending, TestToken);
        var second = coordinator.ShutdownAsync(ExecutionShutdownMode.Drain, TestToken);

        coordinator.IsPendingCancellationRequested.Should().BeTrue();
        coordinator.EffectiveShutdownMode.Should().Be(ExecutionShutdownMode.CancelPending);
        Action checkPending = coordinator.ThrowIfPendingCancellationRequested;
        checkPending.Should().Throw<OperationCanceledException>();

        lease.Dispose();
        await Task.WhenAll(first, second);
        observedMode.Should().Be(ExecutionShutdownMode.CancelPending);
    }

    [Fact]
    public async Task ShutdownAsync_CallerCancellationAndSyncDisposeTimeout_ShouldNotCancelTeardownAsync()
    {
        var releaseTeardown = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var waitCts = new CancellationTokenSource();

        var coordinator = new ExecutionPipelineCoordinator(
            onDrainedAsync: async _ => await releaseTeardown.Task.ConfigureAwait(false),
            disposeTimeout: TimeSpan.Zero);

        var bounded = coordinator.ShutdownAsync(cancellationToken: waitCts.Token);
        var full = coordinator.ShutdownAsync(cancellationToken: TestToken);

        await CancelAsync(waitCts);
        Func<Task> awaitBounded = () => bounded;
        await awaitBounded.Should().ThrowAsync<OperationCanceledException>();

        // Sync Dispose() with TimeSpan.Zero intentionally tested inside async test to verify timeout wait abandonment.
#pragma warning disable VSTHRD103, S6966, MA0042
        coordinator.Dispose();
#pragma warning restore VSTHRD103, S6966, MA0042
        full.IsCompleted.Should().BeFalse();

        releaseTeardown.TrySetResult(true);
        await full;
        await coordinator.DisposeAsync();
    }

    [Fact]
    public Task ShutdownAsync_TeardownFault_ShouldPropagateUnwrappedToSyncAndAsyncCallersAsync()
    {
        var expected = new InvalidOperationException("teardown-boom");
        var coordinator = new ExecutionPipelineCoordinator(
            onDrainedAsync: _ => Task.FromException(expected));

        Action syncDispose = coordinator.Dispose;
        syncDispose.Should().Throw<InvalidOperationException>().WithMessage("teardown-boom");

        Func<Task> asyncDispose = () => coordinator.DisposeAsync().AsTask();
        return asyncDispose.Should().ThrowAsync<InvalidOperationException>().WithMessage("teardown-boom");
    }

    [Fact]
    public async Task ReentrancyPredicate_ShouldRejectEnterShutdownAndDisposeAsync()
    {
        var reentrant = true;
        await using var coordinator = new ExecutionPipelineCoordinator(isReentrant: () => reentrant);

        Action enter = () => _ = coordinator.Enter();
        Action tryEnter = () => _ = coordinator.TryEnter(out _);
        Action shutdown = () => _ = coordinator.ShutdownAsync(cancellationToken: TestToken);
        Action dispose = coordinator.Dispose;
        Func<Task> disposeAsync = () => coordinator.DisposeAsync().AsTask();

        enter.Should().Throw<InvalidOperationException>();
        tryEnter.Should().Throw<InvalidOperationException>();
        shutdown.Should().Throw<InvalidOperationException>();
        dispose.Should().Throw<InvalidOperationException>();
        await disposeAsync.Should().ThrowAsync<InvalidOperationException>();

        reentrant = false;
        await coordinator.ShutdownAsync(cancellationToken: TestToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForDispatcher_ShouldWireReentrancyAndOwnershipLifecycleAsync(bool ownsDispatcher)
    {
        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        await using var worker = new ExecutionWorker<object>(
            factory,
            new ExecutionWorkerOptions { RejectReentrantCalls = true });
        await using var coordinator = ExecutionPipelineCoordinator.ForDispatcher(
            worker,
            ownsDispatcher: ownsDispatcher,
            defaultShutdownMode: ExecutionShutdownMode.Drain);

        using (coordinator.Enter())
        {
            await worker.ExecuteAsync(
                (_, _) =>
                {
                    Action reentrantEnter = () => _ = coordinator.Enter();
                    Action reentrantShutdown = () => _ = coordinator.ShutdownAsync(cancellationToken: CancellationToken.None);
                    reentrantEnter.Should().Throw<InvalidOperationException>();
                    reentrantShutdown.Should().Throw<InvalidOperationException>();
                },
                cancellationToken: TestToken);
        }

        await coordinator.ShutdownAsync(ExecutionShutdownMode.CancelPending, TestToken);

        if (ownsDispatcher)
        {
            Action afterOwnedShutdown = () => _ = worker.ExecuteAsync(static (_, _) => 1, cancellationToken: TestToken);
            afterOwnedShutdown.Should().Throw<ObjectDisposedException>();
        }
        else
        {
            var result = await worker.ExecuteAsync(static (_, _) => 7, cancellationToken: TestToken);
            result.Should().Be(7);
        }
    }

    [Fact]
    public async Task ShutdownAsync_InvalidMode_ShouldThrowArgumentOutOfRangeExceptionAsync()
    {
        await using var coordinator = new ExecutionPipelineCoordinator();
        Action invalid = () => _ = coordinator.ShutdownAsync((ExecutionShutdownMode)123, TestToken);
        invalid.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("shutdownMode");
    }

    private static Task CancelAsync(CancellationTokenSource cts)
    {
#if NET10_0_OR_GREATER
        return cts.CancelAsync();
#else
        cts.Cancel();
        return Task.CompletedTask;
#endif
    }
}
