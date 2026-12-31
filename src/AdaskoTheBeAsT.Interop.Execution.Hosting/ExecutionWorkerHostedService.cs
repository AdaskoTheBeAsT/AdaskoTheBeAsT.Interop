using AdaskoTheBeAsT.Interop.Execution;
using Microsoft.Extensions.Hosting;

namespace AdaskoTheBeAsT.Interop.Execution.Hosting;

/// <summary>
/// <see cref="IHostedService"/> wrapper that drives
/// <see cref="IExecutionDispatcher{TSession}.InitializeAsync"/> on startup and
/// graceful worker teardown on shutdown so the worker thread drains before the host
/// exits.
/// </summary>
/// <typeparam name="TSession">The session type exposed to submitted work items.</typeparam>
public sealed class ExecutionWorkerHostedService<TSession> : IHostedService
    where TSession : class
{
    private readonly IExecutionWorker<TSession> _worker;
    private readonly ExecutionShutdownMode? _shutdownMode;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionWorkerHostedService{TSession}"/> class.
    /// </summary>
    /// <param name="worker">The worker to drive. Must not be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="worker"/> is <see langword="null"/>.</exception>
    public ExecutionWorkerHostedService(IExecutionWorker<TSession> worker)
    {
        _worker = worker ?? throw new ArgumentNullException(nameof(worker));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionWorkerHostedService{TSession}"/> class
    /// with an explicit <see cref="ExecutionShutdownMode"/> override applied during
    /// <see cref="StopAsync"/>.
    /// </summary>
    /// <param name="worker">The worker to drive. Must not be <see langword="null"/>.</param>
    /// <param name="shutdownMode">The shutdown mode passed to <see cref="IExecutionDispatcher{TSession}.ShutdownAsync"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="worker"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="shutdownMode"/> is not a defined <see cref="ExecutionShutdownMode"/> value.</exception>
    public ExecutionWorkerHostedService(
        IExecutionWorker<TSession> worker,
        ExecutionShutdownMode shutdownMode)
        : this(worker)
    {
        if (shutdownMode != ExecutionShutdownMode.Drain && shutdownMode != ExecutionShutdownMode.CancelPending)
        {
            throw new ArgumentOutOfRangeException(nameof(shutdownMode));
        }

        _shutdownMode = shutdownMode;
    }

    /// <summary>Starts the underlying worker.</summary>
    /// <param name="cancellationToken">Cancellation token forwarded to <c>InitializeAsync</c>.</param>
    /// <returns>A task that completes when the worker is ready to accept work.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        return _worker.InitializeAsync(cancellationToken);
    }

    /// <summary>Stops the underlying worker using <c>ShutdownAsync</c> (when a shutdown mode override was configured) or <c>DisposeAsync</c>.</summary>
    /// <param name="cancellationToken">Bounds the wait, not the lifetime of native cleanup.</param>
    /// <returns>A task that completes once the worker thread exits.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_shutdownMode.HasValue)
        {
            return _worker.ShutdownAsync(_shutdownMode.Value, cancellationToken);
        }

        // IDISP007 disabled: this hosted service intentionally drives graceful
        // shutdown of the injected worker from StopAsync so the dedicated worker
        // Thread drains before the host completes. The DI container will also
        // dispose the singleton at container teardown; subsequent external calls
        // await the same underlying worker-exit task.
#pragma warning disable IDISP007
        return ShutdownWait.WaitAsync(_worker.DisposeAsync().AsTask(), cancellationToken);
#pragma warning restore IDISP007
    }
}
