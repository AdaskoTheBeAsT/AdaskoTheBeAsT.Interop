using System;
using System.Runtime.CompilerServices;

namespace AdaskoTheBeAsT.Interop.COM;

/// <summary>
/// Internal validation helper. Uses <c>ArgumentNullException.ThrowIfNull</c>,
/// <c>ArgumentException.ThrowIfNullOrWhiteSpace</c>, and <c>ObjectDisposedException.ThrowIf</c> when available
/// (net8.0+) and falls back to classic explicit checks on .NET Framework.
/// </summary>
internal static class ThrowHelper
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfDisposed(bool condition, object instance)
    {
#if NET10_0_OR_GREATER
        ObjectDisposedException.ThrowIf(condition, instance);
#else
        if (condition)
        {
            throw new ObjectDisposedException(instance.GetType().FullName);
        }
#endif
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#pragma warning disable S3236 // paramName is forwarded from the real caller, not the local 'argument' expression
    public static void ThrowIfNull<T>(T? argument, string paramName)
#pragma warning restore S3236
        where T : class
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentNullException.ThrowIfNull(argument, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (argument is null)
        {
            throw new ArgumentNullException(paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#pragma warning disable S3236 // paramName is forwarded from the real caller, not the local 'argument' expression
    public static void ThrowIfNullOrWhiteSpace(string? argument, string paramName)
#pragma warning restore S3236
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentException.ThrowIfNullOrWhiteSpace(argument, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (argument is null)
        {
            throw new ArgumentNullException(paramName);
        }

        if (string.IsNullOrWhiteSpace(argument))
        {
            throw new ArgumentException("Value cannot be empty or whitespace.", paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }
}
