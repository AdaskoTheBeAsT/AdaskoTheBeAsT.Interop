namespace AdaskoTheBeAsT.Interop.Execution;

internal static class ExecutionHelpers
{
    internal static void TryIgnore(Action action)
    {
        var safeAction = action ?? throw new ArgumentNullException(nameof(action));

        try
        {
            safeAction();
        }
        catch (Exception)
        {
            GC.KeepAlive(safeAction);
        }
    }

    internal static void ValidateShutdownMode(ExecutionShutdownMode shutdownMode, string paramName)
    {
        if (shutdownMode != ExecutionShutdownMode.Drain && shutdownMode != ExecutionShutdownMode.CancelPending)
        {
#pragma warning disable S3928, MA0015, S3236
            throw new ArgumentOutOfRangeException(paramName);
#pragma warning restore S3928, MA0015, S3236
        }
    }

    internal static void ValidateDisposeTimeout(TimeSpan disposeTimeout, string paramName)
    {
        if ((disposeTimeout < TimeSpan.Zero && disposeTimeout != Timeout.InfiniteTimeSpan) ||
            disposeTimeout.TotalMilliseconds > int.MaxValue)
        {
#pragma warning disable S3928, MA0015, S3236
            throw new ArgumentOutOfRangeException(paramName);
#pragma warning restore S3928, MA0015, S3236
        }
    }

    internal static Task WaitForStartupAsync(Task startupTask, CancellationToken cancellationToken)
    {
        // Safe to forward externally-started startup task (VSTHRD003 disabled): completed via
        // RunContinuationsAsynchronously on ExecutionWorker's dedicated Thread.
#pragma warning disable VSTHRD003
        return WaitForCompletionAsync(startupTask, cancellationToken);
#pragma warning restore VSTHRD003
    }

    internal static Task WaitForCompletionAsync(Task task, CancellationToken cancellationToken)
    {
        // Safe to return a task completed externally (VSTHRD003 disabled): task is an
        // internal startup/shutdown/drain TaskCompletionSource completed with
        // RunContinuationsAsynchronously on a dedicated worker thread or thread pool, so
        // no caller SynchronizationContext is captured or inlined.
#pragma warning disable VSTHRD003
        if (task.IsCompleted || !cancellationToken.CanBeCanceled)
        {
            return task;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

#if NET10_0_OR_GREATER
        return task.WaitAsync(cancellationToken);
#else
        return WaitAsyncPolyfillCoreAsync(task, cancellationToken);
#endif
#pragma warning restore VSTHRD003
    }

#if !NET10_0_OR_GREATER
    private static async Task WaitAsyncPolyfillCoreAsync(Task task, CancellationToken cancellationToken)
    {
        // Safe to await a task produced outside this method (VSTHRD003 disabled): the input `task`
        // is owned and completed by an ExecutionWorker / ExecutionPipelineCoordinator background
        // thread with RunContinuationsAsynchronously so continuations do not inline onto the caller.
#pragma warning disable VSTHRD003
        var cancellationTcs = new TaskCompletionSource<object?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using (cancellationToken.Register(state => ((TaskCompletionSource<object?>)state).TrySetCanceled(cancellationToken), cancellationTcs))
        {
            var completed = await Task.WhenAny(task, cancellationTcs.Task).ConfigureAwait(false);
            if (completed != task)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        await task.ConfigureAwait(false);
#pragma warning restore VSTHRD003
    }
#endif
}
