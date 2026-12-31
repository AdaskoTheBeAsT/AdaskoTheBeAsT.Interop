using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Provides floating-point control-word hygiene and Win32 error-dialog suppression around legacy unmanaged calls.
/// </summary>
/// <remarks>
/// <para>
/// Legacy 32-bit and 64-bit C, C++, Delphi, and Fortran DLLs can unmask x87 or SSE floating-point exceptions
/// (such as divide-by-zero or invalid-operation) or alter rounding/precision modes during <c>DllMain</c> or exported
/// entry points, and may trigger modal OS error dialogs when dependencies or data files are missing.
/// </para>
/// <para>
/// <see cref="EnterScope"/> and the zero-allocation <see cref="EnterFrame"/> are strictly thread-scoped:
/// they capture the current thread's floating-point control words and thread error mode, apply thread-level
/// error-mode flags without mutating the process-wide error mode, and on disposal clear pending floating-point
/// exception status bits before restoring the caller's exact rounding, precision, denormal, and exception-mask settings.
/// </para>
/// <para>
/// Process-wide error dialog suppression is performed only when explicitly requested via
/// <see cref="SuppressProcessErrorDialogs"/>.
/// </para>
/// </remarks>
public static class NativeExecutionGuard
{
    /// <summary>
    /// Explicitly suppresses critical-error, fault, and missing-file modal dialogs at both the process level
    /// (<c>SetErrorMode</c>) and the current thread level (<c>SetThreadErrorMode</c>) on Windows.
    /// </summary>
    /// <returns>
    /// The previous process-wide error mode on Windows, or <c>0</c> on non-Windows platforms where this method is a no-op.
    /// </returns>
    public static uint SuppressProcessErrorDialogs()
    {
        if (!NativeExecutionState.IsWindowsHost)
        {
            return 0;
        }

        const uint suppressFlags = (uint)NativeErrorModes.SuppressErrorDialogs;
        var existingProcessMode = WindowsExecutionNativeMethods.GetErrorMode();
        var previousProcessMode = WindowsExecutionNativeMethods.SetErrorMode(existingProcessMode | suppressFlags);

        var existingThreadMode = WindowsExecutionNativeMethods.GetThreadErrorMode();
        _ = WindowsExecutionNativeMethods.SetThreadErrorMode(existingThreadMode | suppressFlags, out _);
        return previousProcessMode;
    }

    /// <summary>
    /// Clears pending floating-point exception flags and masks all hardware floating-point exceptions on the current
    /// thread on Windows without resetting caller rounding or precision modes. No-op on non-Windows platforms.
    /// </summary>
    public static void ResetFloatingPointState()
    {
        if (!NativeExecutionState.IsWindowsHost)
        {
            return;
        }

        _ = WindowsExecutionNativeMethods.ClearFloatingPointStatus();
        if (NativeExecutionState.IsX86Process)
        {
            WindowsExecutionNativeMethods.WriteX86ControlWords(
                WindowsExecutionNativeMethods.McwExceptionMask,
                WindowsExecutionNativeMethods.McwExceptionMask,
                WindowsExecutionNativeMethods.McwExceptionMask,
                WindowsExecutionNativeMethods.McwExceptionMask);
            return;
        }

        _ = WindowsExecutionNativeMethods.ControlFpSafe(
            out _,
            WindowsExecutionNativeMethods.McwExceptionMask,
            WindowsExecutionNativeMethods.McwExceptionMask);
    }

    /// <summary>
    /// Enters a thread-affine execution scope that preserves the caller's floating-point control modes and thread error mode.
    /// </summary>
    /// <param name="threadErrorMode">
    /// Thread-scoped error-dialog suppression flags to enable on the current thread while the scope is active.
    /// Process-wide error mode is never modified by this method.
    /// </param>
    /// <returns>A disposable <see cref="NativeExecutionScope"/> bound to the calling thread.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="threadErrorMode"/> contains unsupported flag bits outside <see cref="NativeErrorModes.SuppressErrorDialogs"/>.
    /// </exception>
    public static NativeExecutionScope EnterScope(
        NativeErrorModes threadErrorMode = NativeErrorModes.SuppressErrorDialogs)
    {
        return new NativeExecutionScope(NativeExecutionState.Capture(threadErrorMode));
    }

    /// <summary>
    /// Enters a zero-allocation, stack-bound, thread-affine execution guard frame that preserves the caller's
    /// floating-point control modes and thread error mode.
    /// </summary>
    /// <param name="threadErrorMode">
    /// Thread-scoped error-dialog suppression flags to enable on the current thread while the frame is active.
    /// Process-wide error mode is never modified by this method.
    /// </param>
    /// <returns>A stack-bound <see cref="NativeExecutionFrame"/> bound to the calling thread.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="threadErrorMode"/> contains unsupported flag bits outside <see cref="NativeErrorModes.SuppressErrorDialogs"/>.
    /// </exception>
    public static NativeExecutionFrame EnterFrame(
        NativeErrorModes threadErrorMode = NativeErrorModes.SuppressErrorDialogs)
    {
        return new NativeExecutionFrame(NativeExecutionState.Capture(threadErrorMode));
    }
}
