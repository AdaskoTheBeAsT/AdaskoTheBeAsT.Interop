using System;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Provides reusable OS and process-architecture guards for native interop sessions and runtimes.
/// </summary>
public static class NativePlatform
{
    /// <summary>
    /// Gets a value indicating whether the current process is running on Windows.
    /// </summary>
#if NET10_0_OR_GREATER
    [SupportedOSPlatformGuard("windows")]
#endif
    public static bool IsWindows => NativeLoader.IsWindows();

    /// <summary>
    /// Gets a value indicating whether the current process is a 32-bit Windows x86 process.
    /// </summary>
#if NET10_0_OR_GREATER
    [SupportedOSPlatformGuard("windows")]
#endif
    public static bool IsWindowsX86 =>
        IsWindows
        && RuntimeInformation.ProcessArchitecture == Architecture.X86;

    /// <summary>
    /// Gets a value indicating whether the current process is a 64-bit Windows x64 process.
    /// </summary>
#if NET10_0_OR_GREATER
    [SupportedOSPlatformGuard("windows")]
#endif
    public static bool IsWindowsX64 =>
        IsWindows
        && RuntimeInformation.ProcessArchitecture == Architecture.X64;

    /// <summary>
    /// Throws <see cref="PlatformNotSupportedException"/> when the current process is not running on Windows.
    /// </summary>
    /// <param name="featureName">Optional component or vendor name included in the exception message.</param>
    public static void ThrowIfNotWindows(string? featureName = null)
    {
        if (!IsWindows)
        {
            throw new PlatformNotSupportedException($"{FormatSubject(featureName)} requires Windows.");
        }
    }

    /// <summary>
    /// Throws <see cref="PlatformNotSupportedException"/> when the current process is not a 32-bit Windows x86 process.
    /// </summary>
    /// <param name="featureName">Optional component or vendor name included in the exception message.</param>
    public static void ThrowIfNotWindowsX86(string? featureName = null)
    {
        if (!IsWindowsX86)
        {
            throw new PlatformNotSupportedException($"{FormatSubject(featureName)} requires a Windows x86 process.");
        }
    }

    /// <summary>
    /// Throws <see cref="PlatformNotSupportedException"/> when the current process is not a 64-bit Windows x64 process.
    /// </summary>
    /// <param name="featureName">Optional component or vendor name included in the exception message.</param>
    public static void ThrowIfNotWindowsX64(string? featureName = null)
    {
        if (!IsWindowsX64)
        {
            throw new PlatformNotSupportedException($"{FormatSubject(featureName)} requires a Windows x64 process.");
        }
    }

    private static string FormatSubject(string? featureName)
    {
        if (featureName is null)
        {
            return "This operation";
        }

        var trimmed = featureName.Trim();
        return trimmed.Length == 0 ? "This operation" : trimmed;
    }
}
