using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.COM;

/// <summary>
/// Provides safe deterministic lifetime helpers for COM Runtime Callable Wrappers (RCWs).
/// </summary>
public static class ComRuntime
{
    /// <summary>
    /// Deterministically releases a COM Runtime Callable Wrapper (RCW) when <paramref name="comObject"/>
    /// is non-<see langword="null"/>, running on Windows, and recognized by <see cref="Marshal.IsComObject(object)"/>.
    /// Managed objects, <see langword="null"/> references, and non-Windows hosts are safely ignored.
    /// </summary>
    /// <param name="comObject">The candidate COM object to release, or <see langword="null"/>.</param>
    public static void FinalRelease(object? comObject)
        => _ = TryFinalRelease(comObject);

    /// <summary>
    /// Attempts to deterministically release a COM Runtime Callable Wrapper (RCW) via
    /// <see cref="Marshal.FinalReleaseComObject(object)"/>.
    /// </summary>
    /// <param name="comObject">The candidate COM object to release, or <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="comObject"/> was a COM RCW on Windows and was released;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryFinalRelease(object? comObject)
    {
        if (comObject is null)
        {
            return false;
        }

#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }
#else
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
        {
            return false;
        }
#endif

        if (!Marshal.IsComObject(comObject))
        {
            return false;
        }

        _ = Marshal.FinalReleaseComObject(comObject);
        return true;
    }
}
