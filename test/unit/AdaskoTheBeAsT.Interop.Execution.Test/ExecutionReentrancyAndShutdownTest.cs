using AwesomeAssertions;
using Xunit;

// Tests intentionally hold worker/pool shutdown tasks, call disposal repeatedly,
// and assert reentrancy rejection inside active delegates and startup hooks.
#pragma warning disable IDISP013, IDISP016, VSTHRD003, S5034, AsyncFixer04

namespace AdaskoTheBeAsT.Interop.Execution.Test;

public sealed class ExecutionReentrancyAndShutdownTest
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    private static CancellationToken TestToken =>
#if NET10_0_OR_GREATER
        TestContext.Current.CancellationToken;
#else
        CancellationToken.None;
#endif

    [Fact]
    public async Task Worker_RejectReentrantCalls_ShouldRejectAllLifecycleAndExecutionCallsFromWorkerThreadAsync()
    {
        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        await using var worker = new ExecutionWorker<object>(
            factory,
            new ExecutionWorkerOptions { RejectReentrantCalls = true });

        worker.IsCurrentThread.Should().BeFalse();
        worker.IsReentrantThread.Should().BeFalse();

        await worker.ExecuteAsync(
            (_, _) =>
            {
                worker.IsCurrentThread.Should().BeTrue();
                worker.IsReentrantThread.Should().BeTrue();
                ((IExecutionReentrancyGuard)worker).IsReentrantThread.Should().BeTrue();
                AssertAllDispatcherCallsRejected(worker);
            },
            cancellationToken: TestToken);
    }

    [Fact]
    public async Task Worker_RejectReentrantCalls_ShouldRejectCallsFromBeforeThreadStartHookAsync()
    {
        ExecutionWorker<object>? worker = null;
        var hookExecuted = false;
        var options = new ExecutionWorkerOptions
        {
            RejectReentrantCalls = true,
            BeforeThreadStart = () =>
            {
                hookExecuted = true;
                worker!.IsCurrentThread.Should().BeFalse();
                worker.IsReentrantThread.Should().BeTrue();
                AssertAllDispatcherCallsRejected(worker);
            },
        };

        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        worker = new ExecutionWorker<object>(factory, options);
        await using (worker)
        {
            await worker.InitializeAsync(TestToken);
            hookExecuted.Should().BeTrue();
            worker.IsReentrantThread.Should().BeFalse();
        }
    }

    [Fact]
    public async Task Pool_RejectReentrantCalls_ShouldRejectCrossWorkerAndStartupHookCallsAsync()
    {
        ExecutionWorkerPool<object>? pool = null;
        var hookExecuted = false;
        var options = new ExecutionWorkerPoolOptions(2)
        {
            RejectReentrantCalls = true,
            BeforeThreadStart = () =>
            {
                hookExecuted = true;
                pool!.IsCurrentThread.Should().BeFalse();
                pool.IsReentrantThread.Should().BeTrue();
                AssertAllDispatcherCallsRejected(pool);
            },
        };

        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        pool = new ExecutionWorkerPool<object>(factory, options);
        await using (pool)
        {
            await pool.InitializeAsync(TestToken);
            hookExecuted.Should().BeTrue();
            pool.IsReentrantThread.Should().BeFalse();

            await pool.ExecuteAsync(
                (_, _) =>
                {
                    pool.IsCurrentThread.Should().BeTrue();
                    pool.IsReentrantThread.Should().BeTrue();
                    ((IExecutionReentrancyGuard)pool).IsReentrantThread.Should().BeTrue();
                    AssertAllDispatcherCallsRejected(pool);
                },
                cancellationToken: TestToken);
        }
    }

    [Fact]
    public void Pool_RejectReentrantCalls_FailedBeforeThreadStartShouldStillAllowCleanup()
    {
        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        var options = new ExecutionWorkerPoolOptions(2)
        {
            RejectReentrantCalls = true,
            BeforeThreadStart = static () => throw new InvalidOperationException("startup-failed"),
        };

        using var pool = new ExecutionWorkerPool<object>(factory, options);
        Action initialize = pool.Initialize;
        initialize.Should().Throw<InvalidOperationException>().WithMessage("startup-failed");
        pool.IsReentrantThread.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShutdownAsync_InvalidMode_ShouldThrowArgumentOutOfRangeExceptionAsync(bool pooled)
    {
        await using var dispatcher = CreateDispatcher(pooled, ExecutionShutdownMode.Drain);
        Action call = () => _ = dispatcher.ShutdownAsync((ExecutionShutdownMode)99, TestToken);
        call.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("shutdownMode");
    }

    [Theory]
    [InlineData(false, ExecutionShutdownMode.Drain, ExecutionShutdownMode.CancelPending, false)]
    [InlineData(false, ExecutionShutdownMode.CancelPending, ExecutionShutdownMode.Drain, true)]
    [InlineData(true, ExecutionShutdownMode.Drain, ExecutionShutdownMode.CancelPending, false)]
    [InlineData(true, ExecutionShutdownMode.CancelPending, ExecutionShutdownMode.Drain, true)]
    public async Task ShutdownAsync_ModeOverride_ShouldOverrideConfiguredDefaultWhenCalledFirstAsync(
        bool pooled,
        ExecutionShutdownMode configuredMode,
        ExecutionShutdownMode overrideMode,
        bool expectedPendingRan)
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var pendingRan = false;

        await using var dispatcher = CreateDispatcher(pooled, configuredMode);
        var active = dispatcher.ExecuteAsync(
            (_, _) =>
            {
                entered.Set();
                release.Wait(Deadline, TestToken).Should().BeTrue();
            },
            cancellationToken: TestToken);

        try
        {
            entered.Wait(Deadline, TestToken).Should().BeTrue();
            var pending = dispatcher.ExecuteAsync(
                (_, _) => pendingRan = true,
                cancellationToken: TestToken);

            // Second shutdown call with opposite mode must NOT override the first caller's mode.
            var firstShutdown = dispatcher.ShutdownAsync(overrideMode, TestToken);
            var secondShutdown = dispatcher.ShutdownAsync(configuredMode, TestToken);
            release.Set();

            await active;
            await Task.WhenAll(firstShutdown, secondShutdown);

            pendingRan.Should().Be(expectedPendingRan);
            pending.IsCanceled.Should().Be(!expectedPendingRan);
        }
        finally
        {
            release.Set();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShutdownAsync_CallerCancellation_ShouldBoundOnlyCallerWaitAndPreserveIdempotencyAsync(bool pooled)
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var waitCts = new CancellationTokenSource();

        await using var dispatcher = CreateDispatcher(pooled, ExecutionShutdownMode.Drain);
        var active = dispatcher.ExecuteAsync(
            (_, _) =>
            {
                entered.Set();
                release.Wait(Deadline, TestToken).Should().BeTrue();
            },
            cancellationToken: TestToken);

        try
        {
            entered.Wait(Deadline, TestToken).Should().BeTrue();

            var boundedWait = dispatcher.ShutdownAsync(cancellationToken: waitCts.Token);
            var fullWait = dispatcher.ShutdownAsync(cancellationToken: TestToken);
            var preCanceledWait = dispatcher.ShutdownAsync(cancellationToken: new CancellationToken(canceled: true));

            preCanceledWait.IsCanceled.Should().BeTrue();
            boundedWait.IsCompleted.Should().BeFalse();

            await CancelAsync(waitCts);
            Func<Task> awaitBounded = () => boundedWait;
            await awaitBounded.Should().ThrowAsync<OperationCanceledException>();

            // Underlying shutdown is still pending until the active delegate finishes.
            fullWait.IsCompleted.Should().BeFalse();
            release.Set();

            await active;
            await fullWait;

            // Once shutdown is already complete, even a canceled token observes completion cleanly.
            var afterComplete = dispatcher.ShutdownAsync(cancellationToken: new CancellationToken(canceled: true));
            afterComplete.Status.Should().Be(TaskStatus.RanToCompletion);
        }
        finally
        {
            release.Set();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShutdownAsync_DefaultNonRejectingMode_ReentrantCallShouldNotDeadlockAsync(bool pooled)
    {
        await using var dispatcher = CreateDispatcher(pooled, ExecutionShutdownMode.Drain);
        await dispatcher.ExecuteAsync(
            (_, _) =>
            {
                var task = dispatcher.ShutdownAsync(ExecutionShutdownMode.CancelPending, CancellationToken.None);
                task.Status.Should().Be(TaskStatus.RanToCompletion);
            },
            cancellationToken: TestToken);

        await dispatcher.ShutdownAsync(cancellationToken: TestToken);
    }

    private static IExecutionDispatcher<object> CreateDispatcher(bool pooled, ExecutionShutdownMode mode)
    {
        var factory = new DelegateExecutionSessionFactory<object>(static (_, _) => new object());
        return pooled
            ? new ExecutionWorkerPool<object>(factory, new ExecutionWorkerPoolOptions(1) { ShutdownMode = mode })
            : new ExecutionWorker<object>(factory, new ExecutionWorkerOptions { ShutdownMode = mode });
    }

    private static void AssertAllDispatcherCallsRejected(IExecutionDispatcher<object> dispatcher)
    {
        Action init = dispatcher.Initialize;
        Action initAsync = () => _ = dispatcher.InitializeAsync(CancellationToken.None);
        Action execVoid = () => _ = dispatcher.ExecuteAsync(static (_, _) => { }, cancellationToken: CancellationToken.None);
        Action execVal = () => _ = dispatcher.ExecuteAsync(static (_, _) => 1, cancellationToken: CancellationToken.None);
        Action execValueVoid = () => _ = dispatcher.ExecuteValueAsync(static (_, _) => { }, cancellationToken: CancellationToken.None).AsTask();
        Action execValueVal = () => _ = dispatcher.ExecuteValueAsync(static (_, _) => 1, cancellationToken: CancellationToken.None).AsTask();
        Action shutdown = () => _ = dispatcher.ShutdownAsync(cancellationToken: CancellationToken.None);
        Action dispose = dispatcher.Dispose;
        Action disposeAsync = () => _ = dispatcher.DisposeAsync().AsTask();

        init.Should().Throw<InvalidOperationException>();
        initAsync.Should().Throw<InvalidOperationException>();
        execVoid.Should().Throw<InvalidOperationException>();
        execVal.Should().Throw<InvalidOperationException>();
        execValueVoid.Should().Throw<InvalidOperationException>();
        execValueVal.Should().Throw<InvalidOperationException>();
        shutdown.Should().Throw<InvalidOperationException>();
        dispose.Should().Throw<InvalidOperationException>();
        disposeAsync.Should().Throw<InvalidOperationException>();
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
