using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Coordinates deterministic native callback shutdown: stops admission, drains active submissions while keeping
/// native callbacks serviced, executes native close/unregister/flush hooks while callback roots remain alive,
/// detects poll/callback-thread reentrant shutdown to avoid self-deadlock, releases roots only after native
/// quiescence, and retains roots while reporting unresolved work on timeout.
/// </summary>
public sealed class NativeCallbackShutdownCoordinator
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<int, int> _pollThreadDepth = [];
    private readonly Dictionary<int, int> _callbackThreadDepth = [];
    private readonly List<object> _managedRoots = [];
    private readonly List<IDisposable> _disposableRoots = [];

    private NativeShutdownState _state = NativeShutdownState.Running;
    private int _activeSubmissions;
    private int _activeCallbacks;
    private int _pendingOperations;
    private TaskCompletionSource<NativeShutdownResult>? _shutdownCompletion;
    private NativeShutdownResult? _shutdownResult;

    /// <summary>
    /// Gets the current shutdown lifecycle state.
    /// </summary>
    public NativeShutdownState State
    {
        get
        {
            lock (_syncRoot)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Gets the number of submissions currently in flight.
    /// </summary>
    public int ActiveSubmissions
    {
        get
        {
            lock (_syncRoot)
            {
                return _activeSubmissions;
            }
        }
    }

    /// <summary>
    /// Gets the number of native callbacks currently executing.
    /// </summary>
    public int ActiveCallbacks
    {
        get
        {
            lock (_syncRoot)
            {
                return _activeCallbacks;
            }
        }
    }

    /// <summary>
    /// Gets the number of pending native operations explicitly tracked by this coordinator.
    /// </summary>
    public int PendingOperations
    {
        get
        {
            lock (_syncRoot)
            {
                return _pendingOperations;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the current managed thread is inside an active poll-thread scope
    /// or native callback invocation tracked by this coordinator.
    /// </summary>
    public bool IsCurrentThreadPollOrCallbackThread
    {
        get
        {
            var threadId = Environment.CurrentManagedThreadId;
            lock (_syncRoot)
            {
                return _pollThreadDepth.ContainsKey(threadId) || _callbackThreadDepth.ContainsKey(threadId);
            }
        }
    }

    /// <summary>
    /// Gets the number of managed and disposable roots currently retained by this coordinator.
    /// </summary>
    public int RetainedRootCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _managedRoots.Count + _disposableRoots.Count;
            }
        }
    }

    /// <summary>
    /// Registers a managed object root (for example, a delegate target or context object) that must remain
    /// strongly referenced through native close/destroy until quiescence is reached.
    /// </summary>
    /// <param name="root">Managed object to keep rooted.</param>
    public void AddManagedRoot(object root)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(root);
#else
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }
#endif

        lock (_syncRoot)
        {
            if (_state == NativeShutdownState.Quiesced)
            {
                throw new InvalidOperationException("Cannot register callback roots after shutdown has quiesced.");
            }

            _managedRoots.Add(root);
        }
    }

    /// <summary>
    /// Registers a disposable root (such as a <see cref="DelegatePin"/> wrapper or native handle) to keep alive
    /// through native close/destroy and dispose only after native quiescence is reached.
    /// </summary>
    /// <param name="root">Disposable resource to retain until quiescence.</param>
    public void AddDisposableRoot(IDisposable root)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(root);
#else
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }
#endif

        lock (_syncRoot)
        {
            if (_state == NativeShutdownState.Quiesced)
            {
                throw new InvalidOperationException("Cannot register disposable callback roots after shutdown has quiesced.");
            }

            _disposableRoots.Add(root);
        }
    }

    /// <summary>
    /// Attempts to enter a new managed submission while admission is open (<see cref="NativeShutdownState.Running"/>).
    /// Returns <see langword="false"/> once draining or shutdown has started.
    /// </summary>
    /// <param name="scope">Receives an active submission scope when admitted.</param>
    /// <returns><see langword="true"/> if admitted; otherwise <see langword="false"/>.</returns>
    public bool TryEnterSubmission(out NativeCallbackActivityScope scope)
    {
        lock (_syncRoot)
        {
            if (_state != NativeShutdownState.Running)
            {
                scope = default;
                return false;
            }

            _activeSubmissions++;
            scope = new NativeCallbackActivityScope(this, NativeCallbackActivityKind.Submission);
            return true;
        }
    }

    /// <summary>
    /// Attempts to enter a native callback execution scope. Succeeds while running, draining, or timed out
    /// (when roots are retained), and rejects only after full quiescence.
    /// </summary>
    /// <param name="scope">Receives an active callback scope when allowed.</param>
    /// <returns><see langword="true"/> if callback execution is permitted; otherwise <see langword="false"/>.</returns>
    public bool TryEnterCallback(out NativeCallbackActivityScope scope)
    {
        var threadId = Environment.CurrentManagedThreadId;
        lock (_syncRoot)
        {
            if (_state == NativeShutdownState.Quiesced)
            {
                scope = default;
                return false;
            }

            _activeCallbacks++;
            IncrementThreadDepthLocked(_callbackThreadDepth, threadId);
            scope = new NativeCallbackActivityScope(this, NativeCallbackActivityKind.Callback);
            return true;
        }
    }

    /// <summary>
    /// Marks the current managed thread as a native poll thread for the duration of the returned scope.
    /// Supports nested scopes on the same thread.
    /// </summary>
    /// <returns>A stack-bound scope clearing the poll-thread marker upon disposal.</returns>
    public NativeCallbackActivityScope EnterPollThread()
    {
        var threadId = Environment.CurrentManagedThreadId;
        lock (_syncRoot)
        {
            IncrementThreadDepthLocked(_pollThreadDepth, threadId);
        }

        return new NativeCallbackActivityScope(this, NativeCallbackActivityKind.PollThread);
    }

    /// <summary>
    /// Increments the count of pending native operations tracked by this coordinator.
    /// </summary>
    public void IncrementPendingOperations()
    {
        lock (_syncRoot)
        {
            _pendingOperations = checked(_pendingOperations + 1);
        }
    }

    /// <summary>
    /// Decrements the count of pending native operations tracked by this coordinator and wakes any shutdown waiter.
    /// </summary>
    public void DecrementPendingOperations()
    {
        lock (_syncRoot)
        {
            if (_pendingOperations <= 0)
            {
                throw new InvalidOperationException("Pending operation count is already zero.");
            }

            _pendingOperations--;
            if (_pendingOperations == 0 && _state == NativeShutdownState.Draining)
            {
                Monitor.PulseAll(_syncRoot);
            }
        }
    }

    /// <summary>
    /// Wakes a waiting shutdown coordinator when external pending-operation state has changed.
    /// </summary>
    public void NotifyProgress()
    {
        lock (_syncRoot)
        {
            Monitor.PulseAll(_syncRoot);
        }
    }

    /// <summary>
    /// Executes shutdown synchronously on a non-poll, non-callback thread.
    /// Throws <see cref="InvalidOperationException"/> if called from a poll or callback thread to prevent self-deadlock.
    /// </summary>
    /// <param name="timeout">Maximum wait duration for draining and quiescence, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="onNativeClose">Optional native close/unregister/flush/destroy hook invoked while roots stay alive.</param>
    /// <param name="onQuiescedReleaseRoots">Optional action invoked only after native quiescence is achieved.</param>
    /// <param name="getExternalPendingOperations">Optional external pending-operation counter (for example, a token table's <c>ActiveCount</c>).</param>
    /// <returns>The shutdown result describing quiescence or remaining unresolved work.</returns>
    public NativeShutdownResult Shutdown(
        TimeSpan timeout,
        Action? onNativeClose = null,
        Action? onQuiescedReleaseRoots = null,
        Func<int>? getExternalPendingOperations = null)
    {
        ValidateTimeout(timeout);
        if (IsCurrentThreadPollOrCallbackThread)
        {
            throw new InvalidOperationException(
                "Synchronous shutdown cannot wait from a poll or native callback thread; call RequestShutdownAsync instead.");
        }

        TaskCompletionSource<NativeShutdownResult> completion;
        lock (_syncRoot)
        {
            if (_shutdownResult is not null)
            {
                return _shutdownResult;
            }

            if (_shutdownCompletion is not null)
            {
                while (_shutdownResult is null)
                {
                    _ = Monitor.Wait(_syncRoot);
                }

                return _shutdownResult;
            }

            _state = NativeShutdownState.Draining;
            completion = new TaskCompletionSource<NativeShutdownResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdownCompletion = completion;
        }

        return ExecuteAndPublishShutdown(
            completion,
            timeout,
            onNativeClose,
            onQuiescedReleaseRoots,
            getExternalPendingOperations);
    }

    /// <summary>
    /// Stops admission synchronously and initiates (or joins) shutdown on a dedicated off-thread coordinator task.
    /// Safe to invoke from inside a poll thread or native callback without deadlocking.
    /// </summary>
    /// <param name="timeout">Maximum wait duration for draining and quiescence, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="onNativeClose">Optional native close/unregister/flush/destroy hook invoked while roots stay alive.</param>
    /// <param name="onQuiescedReleaseRoots">Optional action invoked only after native quiescence is achieved.</param>
    /// <param name="getExternalPendingOperations">Optional external pending-operation counter.</param>
    /// <returns>A task completing with the <see cref="NativeShutdownResult"/>.</returns>
    public Task<NativeShutdownResult> RequestShutdownAsync(
        TimeSpan timeout,
        Action? onNativeClose = null,
        Action? onQuiescedReleaseRoots = null,
        Func<int>? getExternalPendingOperations = null)
    {
        ValidateTimeout(timeout);

        TaskCompletionSource<NativeShutdownResult> completion;
        lock (_syncRoot)
        {
            if (_shutdownCompletion is not null)
            {
#pragma warning disable VSTHRD003 // Idempotent shutdown joins the single off-thread coordinator task created with RunContinuationsAsynchronously.
                return _shutdownCompletion.Task;
#pragma warning restore VSTHRD003
            }

            _state = NativeShutdownState.Draining;
            completion = new TaskCompletionSource<NativeShutdownResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdownCompletion = completion;
        }

        _ = Task.Factory.StartNew(
            () => ExecuteAndPublishShutdown(
                completion,
                timeout,
                onNativeClose,
                onQuiescedReleaseRoots,
                getExternalPendingOperations),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        return completion.Task;
    }

    internal void ExitActivity(NativeCallbackActivityKind kind)
    {
        var threadId = Environment.CurrentManagedThreadId;
        lock (_syncRoot)
        {
            switch (kind)
            {
                case NativeCallbackActivityKind.Submission:
                    if (_activeSubmissions > 0)
                    {
                        _activeSubmissions--;
                        if (_activeSubmissions == 0 && _state == NativeShutdownState.Draining)
                        {
                            Monitor.PulseAll(_syncRoot);
                        }
                    }

                    break;

                case NativeCallbackActivityKind.Callback:
                    DecrementThreadDepthLocked(_callbackThreadDepth, threadId);
                    if (_activeCallbacks > 0)
                    {
                        _activeCallbacks--;
                        if (_activeCallbacks == 0 && _state == NativeShutdownState.Draining)
                        {
                            Monitor.PulseAll(_syncRoot);
                        }
                    }

                    break;

                case NativeCallbackActivityKind.PollThread:
                    DecrementThreadDepthLocked(_pollThreadDepth, threadId);
                    break;

                default:
                    break;
            }
        }
    }

    private static void ValidateTimeout(TimeSpan timeout)
    {
        if (timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "Shutdown timeout must be non-negative or Timeout.InfiniteTimeSpan.");
        }
    }

    private static void IncrementThreadDepthLocked(
        Dictionary<int, int> map,
        int threadId)
    {
        map[threadId] = map.TryGetValue(threadId, out var current) ? current + 1 : 1;
    }

    private static void DecrementThreadDepthLocked(
        Dictionary<int, int> map,
        int threadId)
    {
        if (!map.TryGetValue(threadId, out var current))
        {
            return;
        }

        if (current <= 1)
        {
            _ = map.Remove(threadId);
        }
        else
        {
            map[threadId] = current - 1;
        }
    }

    private static int GetRemainingMilliseconds(
        Stopwatch? stopwatch,
        TimeSpan timeout)
    {
        if (stopwatch is null)
        {
            return Timeout.Infinite;
        }

        var remaining = timeout - stopwatch.Elapsed;
        if (remaining <= TimeSpan.Zero)
        {
            return 0;
        }

        return remaining.TotalMilliseconds >= int.MaxValue ? int.MaxValue : (int)Math.Ceiling(remaining.TotalMilliseconds);
    }

    private static int ComputeQuiescenceWaitMilliseconds(
        int remainingMs,
        bool hasExternalPredicate)
    {
        if (!hasExternalPredicate)
        {
            return remainingMs;
        }

        if (remainingMs == Timeout.Infinite)
        {
            return 10;
        }

        return Math.Min(remainingMs, 10);
    }

    private NativeShutdownResult ExecuteAndPublishShutdown(
        TaskCompletionSource<NativeShutdownResult> completion,
        TimeSpan timeout,
        Action? onNativeClose,
        Action? onQuiescedReleaseRoots,
        Func<int>? getExternalPendingOperations)
    {
        var result = RunShutdownSequence(timeout, onNativeClose, onQuiescedReleaseRoots, getExternalPendingOperations);
        lock (_syncRoot)
        {
            _shutdownResult = result;
            Monitor.PulseAll(_syncRoot);
        }

        _ = completion.TrySetResult(result);
        return result;
    }

    private NativeShutdownResult RunShutdownSequence(
        TimeSpan timeout,
        Action? onNativeClose,
        Action? onQuiescedReleaseRoots,
        Func<int>? getExternalPendingOperations)
    {
        var stopwatch = timeout == Timeout.InfiniteTimeSpan ? null : Stopwatch.StartNew();

        if (!WaitForSubmissionsToDrain(stopwatch, timeout))
        {
            return BuildTimedOutResult(getExternalPendingOperations, closeException: null);
        }

        Exception? closeException = null;
        if (onNativeClose is not null)
        {
            try
            {
                onNativeClose.Invoke();
            }
#pragma warning disable CA1031 // Capture close failures so coordinator never drops roots prematurely or crashes silently.
            catch (Exception ex)
            {
                closeException = ex;
            }
#pragma warning restore CA1031
        }

        var quiesced = WaitForQuiescence(stopwatch, timeout, getExternalPendingOperations);
        if (!quiesced || closeException is not null)
        {
            return BuildTimedOutResult(getExternalPendingOperations, closeException);
        }

        return FinalizeQuiesced(onQuiescedReleaseRoots);
    }

    private bool WaitForSubmissionsToDrain(
        Stopwatch? stopwatch,
        TimeSpan timeout)
    {
        lock (_syncRoot)
        {
            while (_activeSubmissions > 0)
            {
                var remainingMs = GetRemainingMilliseconds(stopwatch, timeout);
                if (remainingMs == 0)
                {
                    return false;
                }

                _ = Monitor.Wait(_syncRoot, remainingMs);
            }

            return true;
        }
    }

    private bool WaitForQuiescence(
        Stopwatch? stopwatch,
        TimeSpan timeout,
        Func<int>? getExternalPendingOperations)
    {
        var hasExternalPredicate = getExternalPendingOperations is not null;
        while (true)
        {
            var externalPending = getExternalPendingOperations?.Invoke() ?? 0;
            lock (_syncRoot)
            {
                if (_activeSubmissions == 0 && _activeCallbacks == 0 && _pendingOperations == 0 && externalPending <= 0)
                {
                    return true;
                }

                var remainingMs = GetRemainingMilliseconds(stopwatch, timeout);
                if (remainingMs == 0)
                {
                    return false;
                }

                var waitMs = ComputeQuiescenceWaitMilliseconds(remainingMs, hasExternalPredicate);
                _ = Monitor.Wait(_syncRoot, waitMs);
            }
        }
    }

    private NativeShutdownResult BuildTimedOutResult(
        Func<int>? getExternalPendingOperations,
        Exception? closeException)
    {
        var externalPending = Math.Max(0, getExternalPendingOperations?.Invoke() ?? 0);
        lock (_syncRoot)
        {
            _state = NativeShutdownState.TimedOut;
            return new NativeShutdownResult(
                NativeShutdownState.TimedOut,
                rootsReleased: false,
                remainingSubmissions: _activeSubmissions,
                remainingCallbacks: _activeCallbacks,
                remainingOperations: checked(_pendingOperations + externalPending),
                closeException: closeException);
        }
    }

    private NativeShutdownResult FinalizeQuiesced(Action? onQuiescedReleaseRoots)
    {
        List<IDisposable> disposablesToRelease;

        lock (_syncRoot)
        {
            _state = NativeShutdownState.Quiesced;
            _managedRoots.Clear();
            disposablesToRelease = [.. _disposableRoots];
            _disposableRoots.Clear();
        }

        for (var i = disposablesToRelease.Count - 1; i >= 0; i--)
        {
            disposablesToRelease[i].Dispose();
        }

        onQuiescedReleaseRoots?.Invoke();

        return new NativeShutdownResult(
            NativeShutdownState.Quiesced,
            rootsReleased: true,
            remainingSubmissions: 0,
            remainingCallbacks: 0,
            remainingOperations: 0,
            closeException: null);
    }
}
