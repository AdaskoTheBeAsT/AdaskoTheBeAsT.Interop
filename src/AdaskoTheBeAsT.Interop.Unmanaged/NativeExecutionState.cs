using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

[StructLayout(LayoutKind.Auto)]
internal readonly struct NativeExecutionState
{
    private readonly bool _isWindowsCaptured;
    private readonly bool _isX86Captured;
    private readonly uint _savedPrimaryFpControl;
    private readonly uint _savedSecondaryFpControl;
    private readonly bool _hasSavedThreadErrorMode;
    private readonly uint _savedThreadErrorMode;

    private NativeExecutionState(
        int ownerThreadId,
        bool isWindows,
        bool isX86,
        uint savedPrimaryFpControl,
        uint savedSecondaryFpControl,
        bool hasSavedThreadErrorMode,
        uint savedThreadErrorMode)
    {
        OwnerThreadId = ownerThreadId;
        _isWindowsCaptured = isWindows;
        _isX86Captured = isX86;
        _savedPrimaryFpControl = savedPrimaryFpControl;
        _savedSecondaryFpControl = savedSecondaryFpControl;
        _hasSavedThreadErrorMode = hasSavedThreadErrorMode;
        _savedThreadErrorMode = savedThreadErrorMode;
    }

    internal static bool IsWindowsHost { get; } = NativeLoader.IsWindows();

    internal static bool IsX86Process { get; } = RuntimeInformation.ProcessArchitecture == Architecture.X86;

    internal int OwnerThreadId { get; }

    internal static NativeExecutionState Capture(NativeErrorModes threadErrorMode)
    {
        if ((threadErrorMode & ~NativeErrorModes.SuppressErrorDialogs) != NativeErrorModes.None)
        {
            throw new ArgumentOutOfRangeException(
                nameof(threadErrorMode),
                threadErrorMode,
                "Only FailCriticalErrors, NoGeneralProtectionFaultErrorBox, and NoOpenFileErrorBox are valid for thread error mode.");
        }

        var ownerThreadId = Environment.CurrentManagedThreadId;
        if (!IsWindowsHost)
        {
            return new NativeExecutionState(
                ownerThreadId,
                isWindows: false,
                isX86: false,
                savedPrimaryFpControl: 0,
                savedSecondaryFpControl: 0,
                hasSavedThreadErrorMode: false,
                savedThreadErrorMode: 0);
        }

        uint savedPrimary;
        uint savedSecondary;
        if (IsX86Process)
        {
            WindowsExecutionNativeMethods.ReadX86ControlWords(out savedPrimary, out savedSecondary);
        }
        else
        {
            _ = WindowsExecutionNativeMethods.ControlFpSafe(out savedPrimary, 0, 0);
            savedSecondary = 0;
        }

        var currentThreadMode = WindowsExecutionNativeMethods.GetThreadErrorMode();
        var targetThreadMode = currentThreadMode | (uint)threadErrorMode;
        var hasSavedErrorMode =
            WindowsExecutionNativeMethods.SetThreadErrorMode(targetThreadMode, out var previousThreadMode);
        if (!hasSavedErrorMode)
        {
            previousThreadMode = currentThreadMode;
        }

        return new NativeExecutionState(
            ownerThreadId,
            isWindows: true,
            IsX86Process,
            savedPrimary,
            savedSecondary,
            hasSavedErrorMode,
            previousThreadMode);
    }

    internal void EnsureOwningThread(string typeName)
    {
        var currentThreadId = Environment.CurrentManagedThreadId;
        if (currentThreadId != OwnerThreadId)
        {
            throw new InvalidOperationException(
                $"{typeName} is thread-affine to managed thread {OwnerThreadId.ToString(CultureInfo.InvariantCulture)} and cannot be used or disposed from thread {currentThreadId.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    internal void RestoreFloatingPoint()
    {
        if (!_isWindowsCaptured)
        {
            return;
        }

        // Always clear pending x87/SSE sticky exception flags BEFORE restoring control masks so
        // previously raised status bits cannot trigger a hardware trap when masks are applied.
        _ = WindowsExecutionNativeMethods.ClearFloatingPointStatus();
        if (_isX86Captured)
        {
            WindowsExecutionNativeMethods.WriteX86ControlWords(
                _savedPrimaryFpControl,
                WindowsExecutionNativeMethods.X87ControlPreserveMask,
                _savedSecondaryFpControl,
                WindowsExecutionNativeMethods.Sse2ControlPreserveMask);
            return;
        }

        if (WindowsExecutionNativeMethods.ControlFpSafe(
                out _,
                _savedPrimaryFpControl,
                WindowsExecutionNativeMethods.Sse2ControlPreserveMask)
            != 0)
        {
            _ = WindowsExecutionNativeMethods.ControlFpSafe(
                out _,
                _savedPrimaryFpControl,
                WindowsExecutionNativeMethods.BasicControlPreserveMask);
        }
    }

    internal void RestoreAll()
    {
        RestoreFloatingPoint();
        if (_isWindowsCaptured && _hasSavedThreadErrorMode)
        {
            _ = WindowsExecutionNativeMethods.SetThreadErrorMode(_savedThreadErrorMode, out _);
        }
    }
}
