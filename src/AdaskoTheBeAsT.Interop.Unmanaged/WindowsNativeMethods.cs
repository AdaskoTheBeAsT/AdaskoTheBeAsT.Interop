using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Security;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable CA1060
#pragma warning disable SA1121
#pragma warning disable SYSLIB1054 // LibraryImport is net7+ only; this class targets all TFMs from net472 upward, so classic DllImport stays

[ExcludeFromCodeCoverage]
internal static class WindowsNativeMethods
{
    internal const uint GetModuleHandleExFlagUnchangedRefcount = 0x00000002;
    internal const uint GetModuleHandleExFlagFromAddress = 0x00000004;
    internal const uint CodePageAcp = 0;
    internal const uint CodePageUtf8 = 65001;
    internal const uint WideCharNoBestFitChars = 0x00000400;
    internal const int ErrorInvalidFlags = 1004;

    private const string KernelLib = "kernel32";
    private const string OleAutLib = "oleaut32";

    [SuppressUnmanagedCodeSecurity]
    [DllImport(
        KernelLib,
        CharSet = CharSet.Unicode,
        BestFitMapping = false,
        SetLastError = true,
        EntryPoint = nameof(LoadLibraryEx))]
    internal static extern IntPtr LoadLibraryEx(
        string fileName,
        IntPtr hFile,
        [MarshalAs(UnmanagedType.U4)] LoadLibraryFlags dwFlags);

#if NETFRAMEWORK
    [ReliabilityContract(Consistency.WillNotCorruptState, Cer.Success)]
#endif
    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, SetLastError = true, EntryPoint = nameof(FreeLibrary))]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool FreeLibrary(IntPtr hModule);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(
        KernelLib,
        CharSet = CharSet.Ansi,
        EntryPoint = nameof(GetProcAddress),
        ExactSpelling = true,
        BestFitMapping = false,
        ThrowOnUnmappableChar = true)]
    internal static extern IntPtr GetProcAddress(
        IntPtr hModule,
        string procname);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(
        KernelLib,
        EntryPoint = nameof(GetProcAddress),
        ExactSpelling = true)]
    internal static extern IntPtr GetProcAddressByOrdinal(
        IntPtr hModule,
        IntPtr ordinal);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, ExactSpelling = true, SetLastError = true, EntryPoint = nameof(GetModuleFileNameW))]
    internal static extern uint GetModuleFileNameW(
        IntPtr hModule,
        IntPtr lpFilename,
        uint nSize);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, ExactSpelling = true, SetLastError = true, EntryPoint = nameof(GetModuleHandleExW))]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetModuleHandleExW(
        uint dwFlags,
        IntPtr lpModuleAddress,
        out IntPtr phModule);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(
        KernelLib,
        CharSet = CharSet.Unicode,
        ExactSpelling = true,
        SetLastError = true,
        EntryPoint = nameof(GetModuleHandleExW))]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetModuleHandleExByNameW(
        uint dwFlags,
        string lpModuleName,
        out IntPtr phModule);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, ExactSpelling = true, EntryPoint = nameof(GetACP))]
    internal static extern uint GetACP();

#pragma warning disable S6640 // P/Invoke declarations over pinned managed/stack buffers for Win32 CP_ACP encoding and decoding.
    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, ExactSpelling = true, SetLastError = true, EntryPoint = nameof(WideCharToMultiByte))]
    internal static extern unsafe int WideCharToMultiByte(
        uint codePage,
        uint dwFlags,
        char* lpWideCharStr,
        int cchWideChar,
        byte* lpMultiByteStr,
        int cbMultiByte,
        byte* lpDefaultChar,
        int* lpUsedDefaultChar);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(KernelLib, ExactSpelling = true, SetLastError = true, EntryPoint = nameof(MultiByteToWideChar))]
    internal static extern unsafe int MultiByteToWideChar(
        uint codePage,
        uint dwFlags,
        byte* lpMultiByteStr,
        int cbMultiByte,
        char* lpWideCharStr,
        int cchWideChar);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(OleAutLib, ExactSpelling = true, EntryPoint = nameof(SysAllocStringByteLen))]
    internal static extern unsafe nint SysAllocStringByteLen(
        byte* psz,
        uint len);
#pragma warning restore S6640

    [SuppressUnmanagedCodeSecurity]
    [DllImport(OleAutLib, ExactSpelling = true, EntryPoint = nameof(SysStringByteLen))]
    internal static extern uint SysStringByteLen(nint bstr);

    [SuppressUnmanagedCodeSecurity]
    [DllImport(OleAutLib, ExactSpelling = true, EntryPoint = nameof(SysFreeString))]
    internal static extern void SysFreeString(nint bstr);
}
#pragma warning restore SYSLIB1054
#pragma warning restore CA1060
