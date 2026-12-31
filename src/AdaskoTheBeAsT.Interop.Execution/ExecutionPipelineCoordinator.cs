using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Coordinates admission, cooperative <see cref="ExecutionShutdownMode.CancelPending"/>
/// signalling, whole-pipeline drain, and idempotent teardown across multi-stage
/// execution pipelines (for example input staging, dedicated-thread native execution,
/// output delivery, and owned dispatcher teardown).
/// </summary>
public sealed class ExecutionPipelineCoordinator : IDisposable, IAsyncDisposable
{
    private static readonly CancellationToken CanceledToken = new(canceled: true);

    private readonly Func<ExecutionShutdownMode, Task>? _onDrainedAsync;
    private readonly Func<bool>? _isReentrant;
#if NET9_0_OR_GREATER
    private readonly Lock _syncRoot = new();
#else
    private readonly object _syncRoot = new();
#endif
    private readonly TaskCompletionSource<object?> _operationsDrained =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _activeOperations;
    private int _stopped;
    private int _cancelPending;
    private int _effectiveShutdownMode;
    private Task? _shutdownTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionPipelineCoordinator"/> class.
    /// </summary>
    /// <param name="onDrainedAsync">
    /// Optional asynchronous teardown callback invoked once after admission stops and
    /// all admitted <see cref="ExecutionPipelineLease"/> instances have been disposed.
    /// Receives the winning <see cref="ExecutionShutdownMode"/> selected by the first
    /// shutdown caller.
    /// </param>
    /// <param name="defaultShutdownMode">
    /// Default shutdown policy used when <see cref="ShutdownAsync"/> is called without an
    /// explicit override, or when <see cref="Dispose"/> / <see cref="DisposeAsync"/> initiates
    /// shutdown. Defaults to <see cref="ExecutionShutdownMode.Drain"/>.
    /// </param>
    /// <param name="disposeTimeout">
    /// Upper bound applied only to synchronous <see cref="Dispose"/> waits. Defaults to
    /// <see cref="Timeout.InfiniteTimeSpan"/>. Timeout abandons only the caller's wait
    /// without cancelling underlying pipeline drain or teardown.
    /// </param>
    /// <param name="isReentrant">
    /// Optional predicate that returns <see langword="true"/> when the current thread
    /// must not re-enter pipeline admission or shutdown (for example a dedicated native
    /// worker thread or synchronous startup callback).
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="defaultShutdownMode"/> or <paramref name="disposeTimeout"/> is out of range.
    /// </exception>
    public ExecutionPipelineCoordinator(
        Func<ExecutionShutdownMode, Task>? onDrainedAsync = null,
        ExecutionShutdownMode defaultShutdownMode = ExecutionShutdownMode.Drain,
        TimeSpan? disposeTimeout = null,
        Func<bool>? isReentrant = null)
    {
        ExecutionHelpers.ValidateShutdownMode(defaultShutdownMode, nameof(defaultShutdownMode));
        var resolvedTimeout = disposeTimeout ?? Timeout.InfiniteTimeSpan;
        ExecutionHelpers.ValidateDisposeTimeout(resolvedTimeout, nameof(disposeTimeout));

        _onDrainedAsync = onDrainedAsync;
        DefaultShutdownMode = defaultShutdownMode;
        _effectiveShutdownMode = (int)defaultShutdownMode;
        DisposeTimeout = resolvedTimeout;
        _isReentrant = isReentrant;
    }

    /// <summary>Gets the instantaneous count of active admitted pipeline operations.</summary>
    public int ActiveOperations => Volatile.Read(ref _activeOperations);

    /// <summary>Gets a value indicating whether pipeline shutdown has been requested.</summary>
    public bool IsShutdownRequested => Volatile.Read(ref _stopped) != 0;

    /// <summary>
    /// Gets a value indicating whether shutdown was initiated with
    /// <see cref="ExecutionShutdownMode.CancelPending"/> so stages that have not yet
    /// entered non-interruptible work should cancel cooperatively.
    /// </summary>
    public bool IsPendingCancellationRequested => Volatile.Read(ref _cancelPending) != 0;

    /// <summary>Gets the configured default <see cref="ExecutionShutdownMode"/>.</summary>
    public ExecutionShutdownMode DefaultShutdownMode { get; }

    /// <summary>
    /// Gets the effective <see cref="ExecutionShutdownMode"/>. Before shutdown begins this
    /// equals <see cref="DefaultShutdownMode"/>; once shutdown starts it reflects the mode
    /// selected by the first shutdown caller.
    /// </summary>
    public ExecutionShutdownMode EffectiveShutdownMode => (ExecutionShutdownMode)Volatile.Read(ref _effectiveShutdownMode);

    /// <summary>Gets the timeout bound applied by synchronous <see cref="Dispose"/>.</summary>
    public TimeSpan DisposeTimeout { get; }

    /// <summary>
    /// Creates an <see cref="ExecutionPipelineCoordinator"/> wired to an
    /// <see cref="IExecutionDispatcher{TSession}"/>. Automatically uses
    /// <see cref="IExecutionReentrancyGuard"/> when implemented by <paramref name="dispatcher"/>
    /// and optionally shuts down <paramref name="dispatcher"/> after all admitted pipeline
    /// operations drain.
    /// </summary>
    /// <typeparam name="TSession">The session type exposed by <paramref name="dispatcher"/>.</typeparam>
    /// <param name="dispatcher">The target execution dispatcher.</param>
    /// <param name="ownsDispatcher">
    /// When <see langword="true"/> (default), calls
    /// <see cref="IExecutionDispatcher{TSession}.ShutdownAsync"/> with the effective
    /// shutdown mode once all admitted pipeline operations have drained.
    /// </param>
    /// <param name="defaultShutdownMode">Default shutdown mode when no override is passed.</param>
    /// <param name="disposeTimeout">Optional synchronous <see cref="Dispose"/> wait bound.</param>
    /// <returns>A configured <see cref="ExecutionPipelineCoordinator"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dispatcher"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="defaultShutdownMode"/> or <paramref name="disposeTimeout"/> is out of range.
    /// </exception>
    public static ExecutionPipelineCoordinator ForDispatcher<TSession>(
        IExecutionDispatcher<TSession> dispatcher,
        bool ownsDispatcher = true,
        ExecutionShutdownMode defaultShutdownMode = ExecutionShutdownMode.Drain,
        TimeSpan? disposeTimeout = null)
        where TSession : class
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(dispatcher);
#else
        if (dispatcher is null)
        {
            throw new ArgumentNullException(nameof(dispatcher));
        }
#endif

        Func<ExecutionShutdownMode, Task>? onDrained = ownsDispatcher
            ? mode => dispatcher.ShutdownAsync(mode, CancellationToken.None)
            : null;
        Func<bool>? isReentrant = dispatcher is IExecutionReentrancyGuard guard
            ? () => guard.IsReentrantThread
            : null;

        return new ExecutionPipelineCoordinator(
            onDrained,
            defaultShutdownMode,
            disposeTimeout,
            isReentrant);
    }

    /// <summary>
    /// Attempts to admit a new operation into the pipeline.
    /// </summary>
    /// <param name="lease">
    /// When this method returns <see langword="true"/>, receives an idempotent
    /// <see cref="ExecutionPipelineLease"/> that must be disposed when the operation
    /// finishes all pipeline stages; otherwise <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if admission succeeded; <see langword="false"/> if shutdown
    /// has already been requested.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The configured reentrancy predicate reported that the current thread must not
    /// re-enter the pipeline.
    /// </exception>
    public bool TryEnter([NotNullWhen(true)] out ExecutionPipelineLease? lease)
    {
        ThrowIfReentrant();

        lock (_syncRoot)
        {
            if (Volatile.Read(ref _stopped) != 0)
            {
                lease = null;
                return false;
            }

            _activeOperations++;
            lease = new ExecutionPipelineLease(this);
            return true;
        }
    }

    /// <summary>
    /// Admits a new operation into the pipeline, throwing <see cref="ObjectDisposedException"/>
    /// if shutdown has already been requested.
    /// </summary>
    /// <returns>An idempotent <see cref="ExecutionPipelineLease"/> tracking the operation.</returns>
    /// <exception cref="InvalidOperationException">
    /// The configured reentrancy predicate reported that the current thread must not
    /// re-enter the pipeline.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Pipeline shutdown has already been requested.</exception>
    public ExecutionPipelineLease Enter()
    {
        ThrowIfReentrant();

        lock (_syncRoot)
        {
#if NET8_0_OR_GREATER
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _stopped) != 0, this);
#else
            if (Volatile.Read(ref _stopped) != 0)
            {
                throw new ObjectDisposedException(nameof(ExecutionPipelineCoordinator));
            }
#endif

            _activeOperations++;
            return new ExecutionPipelineLease(this);
        }
    }

    /// <summary>
    /// Throws <see cref="OperationCanceledException"/> if shutdown was initiated with
    /// <see cref="ExecutionShutdownMode.CancelPending"/>.
    /// </summary>
    /// <exception cref="OperationCanceledException">Pending work cancellation is active.</exception>
    public void ThrowIfPendingCancellationRequested()
    {
        if (IsPendingCancellationRequested)
        {
            throw new OperationCanceledException(CanceledToken);
        }
    }

    /// <summary>
    /// Stops new pipeline admission, drains all admitted operations, and invokes the
    /// configured teardown callback once. Idempotent: repeated calls join the same
    /// shutdown task, and the first caller selects the effective <see cref="ExecutionShutdownMode"/>.
    /// </summary>
    /// <param name="shutdownMode">
    /// Optional shutdown policy override applied only if this call is the first to initiate
    /// shutdown. When <see langword="null"/>, <see cref="DefaultShutdownMode"/> is used.
    /// </param>
    /// <param name="cancellationToken">
    /// Bounds only this caller's wait; cancelling the token does not interrupt pipeline
    /// drain or teardown.
    /// </param>
    /// <returns>
    /// A task that completes once all admitted operations and teardown finish, or faults
    /// with <see cref="OperationCanceledException"/> if <paramref name="cancellationToken"/>
    /// is cancelled first.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The configured reentrancy predicate reported that the current thread must not
    /// re-enter the pipeline.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="shutdownMode"/> is specified and is not a defined
    /// <see cref="ExecutionShutdownMode"/> value.
    /// </exception>
    public Task ShutdownAsync(
        ExecutionShutdownMode? shutdownMode = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfReentrant();
        if (shutdownMode.HasValue)
        {
            ExecutionHelpers.ValidateShutdownMode(shutdownMode.Value, nameof(shutdownMode));
        }

        Task shutdown;
        lock (_syncRoot)
        {
            if (_shutdownTask is null)
            {
                var effectiveMode = shutdownMode ?? DefaultShutdownMode;
                Volatile.Write(ref _effectiveShutdownMode, (int)effectiveMode);
                if (effectiveMode == ExecutionShutdownMode.CancelPending)
                {
                    Volatile.Write(ref _cancelPending, 1);
                }

                Volatile.Write(ref _stopped, 1);
                if (_activeOperations == 0)
                {
                    _operationsDrained.TrySetResult(null);
                }

                _shutdownTask = Task.Run(() => ShutdownCoreAsync(effectiveMode), CancellationToken.None);
                _ = _shutdownTask.ContinueWith(
                    static failed => GC.KeepAlive(failed.Exception),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            shutdown = _shutdownTask;
        }

        return ExecutionHelpers.WaitForCompletionAsync(shutdown, cancellationToken);
    }

    /// <summary>
    /// Asynchronously shuts down the pipeline using <see cref="DefaultShutdownMode"/>
    /// (or joins an already-initiated shutdown).
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that completes when the pipeline finishes draining and tearing down.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(ShutdownAsync(shutdownMode: null, CancellationToken.None));
    }

    /// <summary>
    /// Synchronously shuts down the pipeline, bounding the caller's wait by
    /// <see cref="DisposeTimeout"/> without cancelling underlying drain or teardown.
    /// </summary>
    public void Dispose()
    {
        var shutdownTask = ShutdownAsync(shutdownMode: null, CancellationToken.None);
        var timeout = DisposeTimeout;

        // Safe sync-over-async (VSTHRD002 disabled): _shutdownTask runs via Task.Run on the
        // thread pool with CancellationToken.None and no captured SynchronizationContext, and
        // reentrant worker/startup calls are rejected above via ThrowIfReentrant. Task.Wait
        // bounds only this synchronous wait by DisposeTimeout, while GetAwaiter().GetResult()
        // unwraps any teardown exception when completion occurs within the timeout.
#pragma warning disable VSTHRD002, MA0040
        bool completed;
        try
        {
            completed = shutdownTask.Wait((int)timeout.TotalMilliseconds, CancellationToken.None);
        }
        catch (AggregateException)
        {
            completed = true;
        }

        if (!completed)
        {
            return;
        }

        shutdownTask.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002, MA0040
    }

    internal void ReleaseOperation()
    {
        lock (_syncRoot)
        {
            _activeOperations--;
            if (Volatile.Read(ref _stopped) != 0 && _activeOperations == 0)
            {
                _operationsDrained.TrySetResult(null);
            }
        }
    }

    private void ThrowIfReentrant()
    {
        if (_isReentrant?.Invoke() == true)
        {
            throw new InvalidOperationException(
                "Reentrant calls into the execution pipeline coordinator from an owned worker thread or startup hook are not allowed.");
        }
    }

    private async Task ShutdownCoreAsync(ExecutionShutdownMode effectiveMode)
    {
        // Safe to await externally completed TCS (VSTHRD003 disabled): _operationsDrained is owned
        // by this coordinator and completed via RunContinuationsAsynchronously once the final
        // ExecutionPipelineLease is disposed.
#pragma warning disable VSTHRD003
        await _operationsDrained.Task.ConfigureAwait(false);
#pragma warning restore VSTHRD003

        if (_onDrainedAsync is not null)
        {
            await _onDrainedAsync(effectiveMode).ConfigureAwait(false);
        }
    }
}
