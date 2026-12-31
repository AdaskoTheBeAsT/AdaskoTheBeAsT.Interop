using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Helpers for best-effort multi-step native rollback and teardown that preserve both the primary failure
/// and every cleanup exception without masking root causes.
/// </summary>
public static class NativeCleanup
{
    private const string DefaultCleanupMessage = "One or more native cleanup steps failed.";
    private const string DefaultRollbackMessage = "Native operation and rollback cleanup failed.";

    /// <summary>
    /// Executes <paramref name="action"/> and appends any thrown <see cref="Exception"/> to <paramref name="failures"/>.
    /// </summary>
    /// <param name="action">Cleanup or rollback step to execute.</param>
    /// <param name="failures">Collection receiving any exception thrown by <paramref name="action"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="action"/> succeeded; <see langword="false"/> if an exception was recorded.</returns>
    public static bool Attempt(
        Action action,
        ICollection<Exception> failures)
    {
        ThrowIfNull(action, nameof(action));
        ThrowIfNull(failures, nameof(failures));

        try
        {
            action.Invoke();
            return true;
        }
#pragma warning disable CA1031 // Best-effort cleanup intentionally records all failures for deterministic aggregation.
        catch (Exception ex)
        {
            failures.Add(ex);
            return false;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Throws an <see cref="AggregateException"/> when <paramref name="failures"/> is non-empty, prepending
    /// <paramref name="primaryFailure"/> when supplied; or rethrows <paramref name="primaryFailure"/> directly
    /// with its original stack trace when <paramref name="failures"/> is empty.
    /// </summary>
    /// <param name="failures">Cleanup exceptions collected during rollback or teardown.</param>
    /// <param name="primaryFailure">Optional original exception that triggered rollback.</param>
    /// <param name="message">Optional message for the thrown <see cref="AggregateException"/>.</param>
    public static void ThrowIfFailed(
        IReadOnlyCollection<Exception> failures,
        Exception? primaryFailure = null,
        string? message = null)
    {
        ThrowIfNull(failures, nameof(failures));

        if (failures.Count == 0)
        {
            if (primaryFailure is not null)
            {
                ExceptionDispatchInfo.Capture(primaryFailure).Throw();
            }

            return;
        }

        var combined = new List<Exception>(failures.Count + (primaryFailure is not null ? 1 : 0));
        if (primaryFailure is not null)
        {
            combined.Add(primaryFailure);
        }

        combined.AddRange(failures);

        var defaultMessage = primaryFailure is not null
            ? DefaultRollbackMessage
            : DefaultCleanupMessage;
        var finalMessage = message is not null && !string.IsNullOrWhiteSpace(message)
            ? message
            : defaultMessage;

        throw new AggregateException(finalMessage, combined);
    }

    private static void ThrowIfNull(
        object? value,
        string paramName)
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentNullException.ThrowIfNull(value, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }
}
