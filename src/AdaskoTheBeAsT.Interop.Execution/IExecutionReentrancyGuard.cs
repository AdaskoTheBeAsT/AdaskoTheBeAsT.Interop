namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Optional capability interface implemented by execution dispatchers that bind
/// work or synchronous startup hooks to specific threads and can report whether
/// the calling thread would re-enter the dispatcher.
/// </summary>
public interface IExecutionReentrancyGuard
{
    /// <summary>
    /// Gets a value indicating whether the calling thread is currently executing
    /// inside an owned dedicated worker thread or a synchronous startup callback
    /// where calling back into the dispatcher or an outer pipeline would be reentrant.
    /// </summary>
    bool IsReentrantThread { get; }
}
