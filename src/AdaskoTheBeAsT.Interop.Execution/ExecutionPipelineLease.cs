namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Disposable lease representing an admitted operation tracked by an
/// <see cref="ExecutionPipelineCoordinator"/>.
/// </summary>
public sealed class ExecutionPipelineLease : IDisposable
{
    private readonly ExecutionPipelineCoordinator _coordinator;
    private int _disposed;

    internal ExecutionPipelineLease(ExecutionPipelineCoordinator coordinator)
    {
        _coordinator = coordinator;
    }

    /// <summary>
    /// Gets a value indicating whether this lease has been released.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Releases the pipeline operation claim, signalling pipeline drain completion
    /// if shutdown is active and no admitted operations remain. Safe to call multiple times.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _coordinator.ReleaseOperation();
        }
    }
}
