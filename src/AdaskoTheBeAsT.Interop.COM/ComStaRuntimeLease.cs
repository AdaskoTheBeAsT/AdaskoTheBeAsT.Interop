using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using System.Threading;

namespace AdaskoTheBeAsT.Interop.COM;

#pragma warning disable SA1121 // Use built-in type alias
/// <summary>
/// Thread-affine lease combining optional STA COM/OLE apartment initialization, an optional pre-activation hook,
/// and registration-free COM manifest activation via <see cref="Executor"/>, with automatic rollback on failure
/// and deterministic reverse-order teardown on <see cref="Dispose"/>.
/// </summary>
#if NET10_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public sealed class ComStaRuntimeLease : IDisposable
{
    private readonly Thread _ownerThread;
    private readonly uint _ownerNativeThreadId;
    private readonly IComActivationScope _activationScope;
    private readonly bool _comInitialized;
    private readonly bool _oleInitialized;
    private readonly Action? _uninitializeOle;
    private readonly Action _uninitializeCom;
    private readonly Func<uint> _getCurrentNativeThreadId;
    private int _disposed;

    private ComStaRuntimeLease(
        IComActivationScope activationScope,
        bool comInitialized,
        bool oleInitialized,
        Action? uninitializeOle,
        Action uninitializeCom,
        Func<uint> getCurrentNativeThreadId)
    {
        _ownerThread = Thread.CurrentThread;
#pragma warning disable CC0031 // Only internally supplied non-null delegates reach this constructor.
        _ownerNativeThreadId = getCurrentNativeThreadId();
#pragma warning restore CC0031
        _activationScope = activationScope;
        _comInitialized = comInitialized;
        _oleInitialized = oleInitialized;
        _uninitializeOle = uninitializeOle;
        _uninitializeCom = uninitializeCom;
        _getCurrentNativeThreadId = getCurrentNativeThreadId;
    }

    /// <summary>
    /// Gets the active registration-free COM activation scope owned by this lease.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown after this lease has been disposed.</exception>
    public IComActivationScope ActivationScope
    {
        get
        {
            ThrowHelper.ThrowIfDisposed(Volatile.Read(ref _disposed) != 0, this);
            return _activationScope;
        }
    }

    /// <summary>
    /// Gets a value indicating whether this lease has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Gets a value indicating whether the underlying activation scope is using the Nano Server in-process
    /// class-factory fallback rather than Win32 Side-by-Side activation contexts.
    /// </summary>
    public bool IsUsingNanoServerFallback => _activationScope.IsUsingNanoServerFallback;

    /// <summary>
    /// Gets a value indicating whether this lease entered a balanced <c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c>
    /// STA apartment count on the owning thread.
    /// </summary>
    public bool IsStaInitialized => _comInitialized;

    /// <summary>
    /// Gets a value indicating whether this lease entered a balanced <c>OleInitialize</c> count on the owning thread.
    /// </summary>
    public bool IsOleInitialized => _oleInitialized;

    /// <summary>
    /// Initializes STA COM (and optionally OLE) state on the current thread when it is an STA thread,
    /// runs an optional <paramref name="beforeActivate"/> hook, and activates a single registration-free COM manifest.
    /// </summary>
    /// <param name="dllPath">Full path to the COM DLL assembly.</param>
    /// <param name="manifestPath">Full path to the manifest file describing the COM component.</param>
    /// <param name="options">Optional activation and module-lifetime options.</param>
    /// <param name="initializeOle">
    /// <see langword="true"/> (default) to also enter a balanced <c>OleInitialize</c> count on STA threads;
    /// <see langword="false"/> to enter <c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c> only.
    /// </param>
    /// <param name="beforeActivate">
    /// Optional callback invoked after STA COM/OLE initialization succeeds and before <see cref="Executor.Activate(ICollection{ComPathDescriptor}, ComActivationOptions?)"/> runs
    /// (for example to preload support DLLs).
    /// </param>
    /// <returns>A thread-affine <see cref="ComStaRuntimeLease"/> owning the activation scope and STA/OLE counts.</returns>
    public static ComStaRuntimeLease Activate(
        string dllPath,
        string manifestPath,
        ComActivationOptions? options = null,
        bool initializeOle = true,
        Action? beforeActivate = null)
    {
        var descriptor = new ComPathDescriptor(dllPath, manifestPath);
        return Activate([descriptor], options, initializeOle, beforeActivate);
    }

    /// <summary>
    /// Initializes STA COM (and optionally OLE) state on the current thread when it is an STA thread,
    /// runs an optional <paramref name="beforeActivate"/> hook, and activates one or more registration-free COM manifests.
    /// </summary>
    /// <param name="descriptors">Collection of COM DLL and manifest path descriptors to activate.</param>
    /// <param name="options">Optional activation and module-lifetime options.</param>
    /// <param name="initializeOle">
    /// <see langword="true"/> (default) to also enter a balanced <c>OleInitialize</c> count on STA threads;
    /// <see langword="false"/> to enter <c>CoInitializeEx(COINIT_APARTMENTTHREADED)</c> only.
    /// </param>
    /// <param name="beforeActivate">
    /// Optional callback invoked after STA COM/OLE initialization succeeds and before <see cref="Executor.Activate(ICollection{ComPathDescriptor}, ComActivationOptions?)"/> runs
    /// (for example to preload support DLLs).
    /// </param>
    /// <returns>A thread-affine <see cref="ComStaRuntimeLease"/> owning the activation scope and STA/OLE counts.</returns>
    public static ComStaRuntimeLease Activate(
        ICollection<ComPathDescriptor> descriptors,
        ComActivationOptions? options = null,
        bool initializeOle = true,
        Action? beforeActivate = null)
    {
        EnsureWindowsPlatform();
        ValidateDescriptors(descriptors);

        return ActivateCore(
            initializeOle,
            beforeActivate,
            isCurrentThreadSta: static () => Thread.CurrentThread.GetApartmentState() == ApartmentState.STA,
            ensureStaThreadWarmed: NanoServerOptions.EnsureCurrentStaThreadInitialized,
            initializeComSta: static () => NativeMethods.CoInitializeEx(IntPtr.Zero, NativeMethods.COINIT_APARTMENTTHREADED),
            uninitializeCom: NativeMethods.CoUninitialize,
            initializeOleWithFallbackSelection: InitializeOleRuntime,
            activateScope: () => Executor.Activate(descriptors, options),
            getCurrentNativeThreadId: NativeMethods.GetCurrentThreadId);
    }

    /// <summary>
    /// Releases the owned registration-free COM activation scope first and then uninitializes any owned
    /// OLE and COM STA apartment counts on the creating thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when called from a thread other than the thread that activated the lease.
    /// </exception>
#pragma warning disable CA1065, S3877 // Wrong-thread COM teardown must be rejected rather than corrupting another thread's apartment.
    public void Dispose()
    {
        ValidateOwnerThread();
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Exception? primary = null;
        primary = InvokeCleanupStep(_activationScope.Dispose, primary);

        if (_oleInitialized && _uninitializeOle is not null)
        {
            primary = InvokeCleanupStep(_uninitializeOle, primary);
        }

        if (_comInitialized)
        {
            primary = InvokeCleanupStep(_uninitializeCom, primary);
        }

        if (primary is not null)
        {
            ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }
#pragma warning restore CA1065, S3877

    internal static ComStaRuntimeLease ActivateCore(
        bool initializeOle,
        Action? beforeActivate,
        Func<bool> isCurrentThreadSta,
        Action ensureStaThreadWarmed,
        Func<int> initializeComSta,
        Action uninitializeCom,
        Func<Action> initializeOleWithFallbackSelection,
        Func<ComCreateResult<IComActivationScope>> activateScope,
        Func<uint> getCurrentNativeThreadId)
    {
        var comInitialized = false;
        var oleInitialized = false;
        Action? uninitializeOle = null;

        try
        {
#pragma warning disable CC0031 // Only internally supplied non-null delegates reach ActivateCore.
            if (isCurrentThreadSta())
            {
                EnterStaApartment(
                    initializeOle,
                    ensureStaThreadWarmed,
                    initializeComSta,
                    initializeOleWithFallbackSelection,
                    ref comInitialized,
                    ref oleInitialized,
                    ref uninitializeOle);
            }

            beforeActivate?.Invoke();

            var activationResult = activateScope();
#pragma warning restore CC0031
            if (!activationResult.Success || activationResult.Value is null)
            {
                if (activationResult.Exception is not null)
                {
                    ExceptionDispatchInfo.Capture(activationResult.Exception).Throw();
                }

                throw new InvalidOperationException("Registration-free COM activation failed without an exception.");
            }

            return new ComStaRuntimeLease(
                activationResult.Value,
                comInitialized,
                oleInitialized,
                uninitializeOle,
                uninitializeCom,
                getCurrentNativeThreadId);
        }
        catch
        {
            RollbackApartment(oleInitialized, uninitializeOle, comInitialized, uninitializeCom);
            throw;
        }
    }

    private static void EnterStaApartment(
        bool initializeOle,
        Action ensureStaThreadWarmed,
        Func<int> initializeComSta,
        Func<Action> initializeOleWithFallbackSelection,
        ref bool comInitialized,
        ref bool oleInitialized,
        ref Action? uninitializeOle)
    {
#pragma warning disable CC0031 // Only internally supplied non-null delegates reach EnterStaApartment.
        ensureStaThreadWarmed();

        var comHr = initializeComSta();
        if (comHr == NativeMethods.RPC_E_CHANGED_MODE)
        {
            var inner = new COMException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "CoInitializeEx(COINIT_APARTMENTTHREADED) failed (HRESULT: 0x{0:X8}).",
                    comHr),
                comHr);
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Cannot activate a COM STA runtime lease on thread {0} because COM is already initialized as MTA (RPC_E_CHANGED_MODE).",
                    Environment.CurrentManagedThreadId),
                inner);
        }

        if (comHr < 0)
        {
            throw new COMException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "CoInitializeEx(COINIT_APARTMENTTHREADED) failed (HRESULT: 0x{0:X8}).",
                    comHr),
                comHr);
        }

        comInitialized = true;

        if (initializeOle)
        {
            uninitializeOle = initializeOleWithFallbackSelection();
            oleInitialized = true;
        }
#pragma warning restore CC0031
    }

    private static void EnsureWindowsPlatform()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("ComStaRuntimeLease is only supported on Windows.");
        }
#else
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
        {
            throw new PlatformNotSupportedException("ComStaRuntimeLease is only supported on Windows.");
        }
#endif
    }

    private static void ValidateDescriptors(ICollection<ComPathDescriptor> descriptors)
    {
        ThrowHelper.ThrowIfNull(descriptors, nameof(descriptors));
        if (descriptors.Count == 0)
        {
            throw new ArgumentException("COM path descriptors collection cannot be empty.", nameof(descriptors));
        }

#pragma warning disable S3267 // Avoid LINQ allocation during argument validation.
        foreach (var descriptor in descriptors)
        {
            if (descriptor is null)
            {
                throw new ArgumentException("COM path descriptors collection cannot contain null elements.", nameof(descriptors));
            }
        }
#pragma warning restore S3267
    }

    private static Action InitializeOleRuntime()
    {
        if (NanoServerOle2Shim.IsInProcessFallbackActive)
        {
            var fallbackHr = NanoServerOle2Shim.OleInitializeImpl(IntPtr.Zero);
            if (fallbackHr < 0)
            {
                throw new COMException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "OleInitialize failed via Nano Server fallback (HRESULT: 0x{0:X8}).",
                        fallbackHr),
                    fallbackHr);
            }

            return NanoServerOle2Shim.OleUninitializeImpl;
        }

        var hr = NativeMethods.OleInitialize(IntPtr.Zero);
        if (hr < 0)
        {
            throw new COMException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "OleInitialize failed (HRESULT: 0x{0:X8}).",
                    hr),
                hr);
        }

        return NativeMethods.OleUninitialize;
    }

    private static void RollbackApartment(
        bool oleInitialized,
        Action? uninitializeOle,
        bool comInitialized,
        Action uninitializeCom)
    {
        Exception? ignored = null;
        if (oleInitialized && uninitializeOle is not null)
        {
            ignored = InvokeCleanupStep(uninitializeOle, ignored);
        }

        if (comInitialized)
        {
            _ = InvokeCleanupStep(uninitializeCom, ignored);
        }
    }

    private static Exception? InvokeCleanupStep(Action step, Exception? primary)
    {
        try
        {
#pragma warning disable CC0031 // Only internally supplied non-null cleanup steps reach this helper.
            step();
#pragma warning restore CC0031
        }
        catch (Exception ex)
        {
            primary ??= ex;
        }

        return primary;
    }

    private void ValidateOwnerThread()
    {
        if (_ownerThread != Thread.CurrentThread || _getCurrentNativeThreadId() != _ownerNativeThreadId)
        {
            throw new InvalidOperationException(
                "ComStaRuntimeLease can only be disposed on the thread that activated it.");
        }
    }
}
#pragma warning restore SA1121
