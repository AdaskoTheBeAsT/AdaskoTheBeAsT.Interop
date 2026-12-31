using System;

namespace AdaskoTheBeAsT.Interop.Threading;

/// <summary>
/// Platform-safe worker-thread STA verification and apartment-scope callbacks suitable for
/// direct assignment to execution worker pool lifecycle hooks without per-caller OS guards.
/// </summary>
public static class StaWorkerHooks
{
    /// <summary>
    /// Verifies that the calling worker thread has managed <see cref="System.Threading.ApartmentState.STA"/>
    /// on Windows; performs no operation on non-Windows platforms.
    /// </summary>
    /// <param name="workerIndex">Zero-based worker index supplied by the hosting pool.</param>
    public static void VerifyManagedStaOnWindows(int workerIndex)
    {
        _ = workerIndex;
#if NET10_0_OR_GREATER
        if (OperatingSystem.IsWindows())
#else
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
#endif
        {
            StaApartment.VerifyCurrentThreadSta(verifyNativeApartment: false);
        }
    }

    /// <summary>
    /// Verifies that the calling worker thread has both managed and native COM STA apartment
    /// membership on Windows; performs no operation on non-Windows platforms.
    /// </summary>
    /// <param name="workerIndex">Zero-based worker index supplied by the hosting pool.</param>
    public static void VerifyNativeStaOnWindows(int workerIndex)
    {
        _ = workerIndex;
#if NET10_0_OR_GREATER
        if (OperatingSystem.IsWindows())
#else
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
#endif
        {
            StaApartment.VerifyCurrentThreadSta(verifyNativeApartment: true);
        }
    }

    /// <summary>
    /// Enters a balanced COM STA apartment scope (<c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c>)
    /// on Windows, or returns <see langword="null"/> on non-Windows platforms.
    /// </summary>
    /// <param name="workerIndex">Zero-based worker index supplied by the hosting pool.</param>
    /// <returns>An <see cref="IDisposable"/> STA apartment scope on Windows, or <see langword="null"/> off Windows.</returns>
    public static IDisposable? EnterStaScopeOnWindows(int workerIndex)
    {
        _ = workerIndex;
#if NET10_0_OR_GREATER
        return OperatingSystem.IsWindows()
            ? StaApartment.EnterScope(initializeOle: false)
            : null;
#else
        return Environment.OSVersion.Platform == PlatformID.Win32NT
            ? StaApartment.EnterScope(initializeOle: false)
            : null;
#endif
    }

    /// <summary>
    /// Enters a balanced COM STA and OLE apartment scope (<c>CoInitializeEx</c> + <c>OleInitialize</c>)
    /// on Windows, or returns <see langword="null"/> on non-Windows platforms.
    /// </summary>
    /// <param name="workerIndex">Zero-based worker index supplied by the hosting pool.</param>
    /// <returns>An <see cref="IDisposable"/> OLE STA apartment scope on Windows, or <see langword="null"/> off Windows.</returns>
    public static IDisposable? EnterOleStaScopeOnWindows(int workerIndex)
    {
        _ = workerIndex;
#if NET10_0_OR_GREATER
        return OperatingSystem.IsWindows()
            ? StaApartment.EnterScope(initializeOle: true)
            : null;
#else
        return Environment.OSVersion.Platform == PlatformID.Win32NT
            ? StaApartment.EnterScope(initializeOle: true)
            : null;
#endif
    }

    /// <summary>
    /// Returns a worker-thread startup callback that verifies STA state on Windows.
    /// </summary>
    /// <param name="verifyNativeApartment">
    /// <see langword="true"/> to also verify native COM STA membership; <see langword="false"/> for managed STA only.
    /// </param>
    /// <returns>A platform-safe <see cref="Action{T}"/> delegate.</returns>
    public static Action<int> CreateStaVerifier(bool verifyNativeApartment = false) =>
        verifyNativeApartment ? VerifyNativeStaOnWindows : VerifyManagedStaOnWindows;

    /// <summary>
    /// Returns a worker-thread scope factory that enters a balanced STA (and optionally OLE) scope on Windows.
    /// </summary>
    /// <param name="initializeOle">
    /// <see langword="true"/> (default) to also enter a balanced <c>OleInitialize</c> count;
    /// <see langword="false"/> for <c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c> only.
    /// </param>
    /// <returns>A platform-safe <see cref="Func{T, TResult}"/> delegate.</returns>
    public static Func<int, IDisposable?> CreateScopeFactory(bool initializeOle = true) =>
        initializeOle ? EnterOleStaScopeOnWindows : EnterStaScopeOnWindows;
}
