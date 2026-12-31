using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Outcome reported by <see cref="NativeCallbackShutdownCoordinator"/> after draining and waiting for native quiescence.
/// </summary>
public sealed class NativeShutdownResult(
    NativeShutdownState finalState,
    bool rootsReleased,
    int remainingSubmissions,
    int remainingCallbacks,
    int remainingOperations,
    Exception? closeException = null)
{
    /// <summary>
    /// Gets the final state reached by the shutdown sequence.
    /// </summary>
    public NativeShutdownState FinalState { get; } = finalState;

    /// <summary>
    /// Gets a value indicating whether native quiescence was reached cleanly and roots were released.
    /// </summary>
    public bool IsQuiesced => FinalState == NativeShutdownState.Quiesced;

    /// <summary>
    /// Gets a value indicating whether shutdown did not reach quiescence within the configured timeout.
    /// </summary>
    public bool TimedOut => FinalState == NativeShutdownState.TimedOut;

    /// <summary>
    /// Gets a value indicating whether registered callback roots and disposable resources were released.
    /// Always <see langword="false"/> when unresolved native work remained.
    /// </summary>
    public bool RootsReleased { get; } = rootsReleased;

    /// <summary>
    /// Gets the number of submissions still active when shutdown finished.
    /// </summary>
    public int RemainingSubmissions { get; } = remainingSubmissions;

    /// <summary>
    /// Gets the number of native callbacks still executing when shutdown finished.
    /// </summary>
    public int RemainingCallbacks { get; } = remainingCallbacks;

    /// <summary>
    /// Gets the number of pending native operations still unresolved when shutdown finished.
    /// </summary>
    public int RemainingOperations { get; } = remainingOperations;

    /// <summary>
    /// Gets any exception thrown by the native close/flush callback, if one occurred.
    /// </summary>
    public Exception? CloseException { get; } = closeException;
}
