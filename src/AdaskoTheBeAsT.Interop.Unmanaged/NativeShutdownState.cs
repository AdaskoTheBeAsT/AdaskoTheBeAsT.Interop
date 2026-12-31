namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Lifecycle state of a <see cref="NativeCallbackShutdownCoordinator"/>.
/// </summary>
public enum NativeShutdownState
{
    /// <summary>
    /// Admission is open; both submissions and native callbacks are accepted.
    /// </summary>
    Running = 0,

    /// <summary>
    /// Admission is closed; in-flight submissions are draining while native callbacks continue to be serviced.
    /// </summary>
    Draining = 1,

    /// <summary>
    /// Native close/flush completed and all submissions, callbacks, and pending operations reached zero;
    /// callback roots have been released.
    /// </summary>
    Quiesced = 2,

    /// <summary>
    /// Shutdown timed out or faulted before native quiescence; unresolved work is reported and roots are retained.
    /// </summary>
    TimedOut = 3,
}
