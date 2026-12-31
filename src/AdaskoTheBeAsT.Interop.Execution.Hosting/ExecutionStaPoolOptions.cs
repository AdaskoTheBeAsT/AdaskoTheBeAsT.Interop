using AdaskoTheBeAsT.Interop.Execution;

namespace AdaskoTheBeAsT.Interop.Execution.Hosting;

/// <summary>
/// Declarative preset values and optional lifecycle hooks applied to an
/// <see cref="ExecutionWorkerPoolOptions"/> instance via
/// <see cref="ExecutionPoolConfiguration.ConfigureStaPool(ExecutionWorkerPoolOptions, ExecutionStaPoolOptions)"/>.
/// </summary>
public sealed class ExecutionStaPoolOptions
{
    /// <summary>Gets or sets the pool's diagnostic name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the configured number of STA workers.</summary>
    public int WorkerCount { get; set; } = 1;

    /// <summary>Gets or sets the configured per-worker queue capacity.</summary>
    public int QueueCapacity { get; set; }

    /// <summary>Gets or sets the session recycle threshold, or zero to disable recycling.</summary>
    public int MaxOperationsPerSession { get; set; }

    /// <summary>
    /// Gets or sets an optional maximum worker thread stack size in bytes.
    /// When <see langword="null"/>, the target <see cref="ExecutionWorkerPoolOptions.MaxStackSize"/> is left unchanged.
    /// </summary>
    public int? MaxStackSize { get; set; }

    /// <summary>
    /// Gets or sets an optional synchronous <see cref="ExecutionWorkerPoolOptions.DisposeTimeout"/> override.
    /// When <see langword="null"/>, the standard STA preset default (10 seconds) is applied.
    /// </summary>
    public TimeSpan? DisposeTimeout { get; set; }

    /// <summary>
    /// Gets or sets an optional preparation callback assigned to
    /// <see cref="ExecutionWorkerPoolOptions.BeforeThreadStart"/> when non-<see langword="null"/>.
    /// </summary>
    public Action? BeforeThreadStart { get; set; }

    /// <summary>
    /// Gets or sets an optional per-worker startup callback assigned to
    /// <see cref="ExecutionWorkerPoolOptions.OnWorkerThreadStart"/> when non-<see langword="null"/>.
    /// </summary>
    public Action<int>? OnWorkerThreadStart { get; set; }

    /// <summary>
    /// Gets or sets an optional per-worker thread-scope factory assigned to
    /// <see cref="ExecutionWorkerPoolOptions.CreateWorkerThreadScope"/> when non-<see langword="null"/>.
    /// </summary>
    public Func<int, IDisposable?>? CreateWorkerThreadScope { get; set; }

    /// <summary>
    /// Gets or sets an optional <see cref="ExecutionWorkerPoolOptions.RejectReentrantCalls"/> override.
    /// When <see langword="null"/>, the target <see cref="ExecutionWorkerPoolOptions.RejectReentrantCalls"/>
    /// is left unchanged.
    /// </summary>
    public bool? RejectReentrantCalls { get; set; }
}
