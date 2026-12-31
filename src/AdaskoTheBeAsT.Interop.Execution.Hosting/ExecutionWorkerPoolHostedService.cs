using AdaskoTheBeAsT.Interop.Execution;
using Microsoft.Extensions.Hosting;

namespace AdaskoTheBeAsT.Interop.Execution.Hosting;

/// <summary>
/// <see cref="IHostedService"/> wrapper that drives
/// <see cref="IExecutionDispatcher{TSession}.InitializeAsync"/> on startup and
/// graceful pool teardown on shutdown so every pool worker drains before the host
/// exits.
/// </summary>
/// <typeparam name="TSession">The session type exposed to submitted work items.</typeparam>
public sealed class ExecutionWorkerPoolHostedService<TSession> : IHostedService
    where TSession : class
{
    private readonly IExecutionWorkerPool<TSession> _pool;
    private readonly ExecutionShutdownMode? _shutdownMode;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionWorkerPoolHostedService{TSession}"/> class.
    /// </summary>
    /// <param name="pool">The pool to drive. Must not be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pool"/> is <see langword="null"/>.</exception>
    public ExecutionWorkerPoolHostedService(IExecutionWorkerPool<TSession> pool)
    {
        _pool = pool ?? throw new ArgumentNullException(nameof(pool));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutionWorkerPoolHostedService{TSession}"/> class
    /// with an explicit <see cref="ExecutionShutdownMode"/> override applied during
    /// <see cref="StopAsync"/>.
    /// </summary>
    /// <param name="pool">The pool to drive. Must not be <see langword="null"/>.</param>
    /// <param name="shutdownMode">The shutdown mode passed to <see cref="IExecutionDispatcher{TSession}.ShutdownAsync"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pool"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="shutdownMode"/> is not a defined <see cref="ExecutionShutdownMode"/> value.</exception>
    public ExecutionWorkerPoolHostedService(
        IExecutionWorkerPool<TSession> pool,
        ExecutionShutdownMode shutdownMode)
        : this(pool)
    {
        if (shutdownMode != ExecutionShutdownMode.Drain && shutdownMode != ExecutionShutdownMode.CancelPending)
        {
            throw new ArgumentOutOfRangeException(nameof(shutdownMode));
        }

        _shutdownMode = shutdownMode;
    }

    /// <summary>Starts every worker in the pool concurrently.</summary>
    /// <param name="cancellationToken">Cancellation token forwarded to <c>InitializeAsync</c>.</param>
    /// <returns>A task that completes when every worker is ready to accept work.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        return _pool.InitializeAsync(cancellationToken);
    }

    /// <summary>Stops every worker using <c>ShutdownAsync</c> (when a shutdown mode override was configured) or pool <c>DisposeAsync</c>.</summary>
    /// <param name="cancellationToken">Bounds the wait, not the lifetime of native cleanup.</param>
    /// <returns>A task that completes once every worker thread exits.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_shutdownMode.HasValue)
        {
            return _pool.ShutdownAsync(_shutdownMode.Value, cancellationToken);
        }

        // IDISP007 disabled: this hosted service intentionally drives graceful
        // shutdown of the injected pool from StopAsync so every worker Thread
        // drains before the host completes. The DI container will also dispose
        // the singleton at container teardown; subsequent external calls await
        // the same underlying pool-exit task.
#pragma warning disable IDISP007
        return ShutdownWait.WaitAsync(_pool.DisposeAsync().AsTask(), cancellationToken);
#pragma warning restore IDISP007
    }
}
