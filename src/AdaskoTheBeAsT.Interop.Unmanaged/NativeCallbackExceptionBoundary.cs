using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Captures the first managed exception raised inside an unmanaged callback entry point using
/// <see cref="ExceptionDispatchInfo"/>, returns a native-safe fallback value, and rethrows with the
/// original stack trace once execution returns to managed code.
/// </summary>
public sealed class NativeCallbackExceptionBoundary
{
    private ExceptionDispatchInfo? _firstException;

    /// <summary>
    /// Gets a value indicating whether an exception has been captured.
    /// </summary>
    public bool HasException => Volatile.Read(ref _firstException) is not null;

    /// <summary>
    /// Gets the first captured exception, or <see langword="null"/> if none was captured.
    /// </summary>
    public Exception? CapturedException => Volatile.Read(ref _firstException)?.SourceException;

    /// <summary>
    /// Records <paramref name="exception"/> if no earlier exception has already been captured.
    /// </summary>
    /// <param name="exception">Managed exception caught at the native callback boundary.</param>
    public void Capture(Exception exception)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(exception);
#else
        if (exception is null)
        {
            throw new ArgumentNullException(nameof(exception));
        }
#endif

        _ = Interlocked.CompareExchange(
            ref _firstException,
            ExceptionDispatchInfo.Capture(exception),
            comparand: null);
    }

    /// <summary>
    /// Invokes <paramref name="callback"/> inside a non-throwing native boundary, returning
    /// <paramref name="fallbackResult"/> and capturing the first exception if <paramref name="callback"/> faults.
    /// </summary>
    /// <typeparam name="TResult">Native-safe return value type.</typeparam>
    /// <param name="callback">Managed callback body.</param>
    /// <param name="fallbackResult">Value returned to native code if <paramref name="callback"/> throws.</param>
    /// <returns>The callback return value, or <paramref name="fallbackResult"/> on exception.</returns>
    public TResult Invoke<TResult>(
        Func<TResult> callback,
        TResult fallbackResult)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        try
        {
            return callback.Invoke();
        }
#pragma warning disable CA1031 // Managed exceptions must never cross back through an unmanaged callback boundary.
        catch (Exception ex)
        {
            Capture(ex);
            return fallbackResult;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Invokes <paramref name="callback"/> with explicit <paramref name="state"/> inside a non-throwing native boundary,
    /// returning <paramref name="fallbackResult"/> and capturing the first exception if <paramref name="callback"/> faults.
    /// </summary>
    /// <typeparam name="TState">Caller-supplied state type.</typeparam>
    /// <typeparam name="TResult">Native-safe return value type.</typeparam>
    /// <param name="state">State passed to <paramref name="callback"/> without closure allocation.</param>
    /// <param name="callback">Managed callback body.</param>
    /// <param name="fallbackResult">Value returned to native code if <paramref name="callback"/> throws.</param>
    /// <returns>The callback return value, or <paramref name="fallbackResult"/> on exception.</returns>
    public TResult Invoke<TState, TResult>(
        TState state,
        Func<TState, TResult> callback,
        TResult fallbackResult)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        try
        {
            return callback.Invoke(state);
        }
#pragma warning disable CA1031 // Managed exceptions must never cross back through an unmanaged callback boundary.
        catch (Exception ex)
        {
            Capture(ex);
            return fallbackResult;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Invokes void <paramref name="callback"/> inside a non-throwing native boundary,
    /// capturing the first exception if <paramref name="callback"/> faults.
    /// </summary>
    /// <param name="callback">Managed callback body.</param>
    public void Invoke(Action callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        try
        {
            callback.Invoke();
        }
#pragma warning disable CA1031 // Managed exceptions must never cross back through an unmanaged callback boundary.
        catch (Exception ex)
        {
            Capture(ex);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Invokes void <paramref name="callback"/> with explicit <paramref name="state"/> inside a non-throwing native boundary,
    /// capturing the first exception if <paramref name="callback"/> faults.
    /// </summary>
    /// <typeparam name="TState">Caller-supplied state type.</typeparam>
    /// <param name="state">State passed to <paramref name="callback"/> without closure allocation.</param>
    /// <param name="callback">Managed callback body.</param>
    public void Invoke<TState>(
        TState state,
        Action<TState> callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        try
        {
            callback.Invoke(state);
        }
#pragma warning disable CA1031 // Managed exceptions must never cross back through an unmanaged callback boundary.
        catch (Exception ex)
        {
            Capture(ex);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Rethrows the first captured exception with its original stack trace preserved, if any.
    /// </summary>
    public void ThrowIfFaulted()
    {
        Volatile.Read(ref _firstException)?.Throw();
    }

    /// <summary>
    /// Clears any previously captured exception so the boundary can be reused for a subsequent synchronous call.
    /// </summary>
    public void Reset()
    {
        Volatile.Write(ref _firstException, value: null);
    }
}
