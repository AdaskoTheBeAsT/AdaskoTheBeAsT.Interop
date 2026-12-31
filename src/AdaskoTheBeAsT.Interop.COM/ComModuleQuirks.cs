using System;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif

namespace AdaskoTheBeAsT.Interop.COM;

#pragma warning disable SA1121 // Use built-in type alias
/// <summary>
/// Explicit, opt-in per-module compatibility helpers for legacy native COM binaries that exhibit
/// non-conforming Win32 COM lifetime behavior inside shared managed worker apartments.
/// </summary>
#if NET10_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public static class ComModuleQuirks
{
    /// <summary>
    /// Gets a static, process-lifetime unmanaged <c>stdcall</c> function pointer implementing <c>SHLWAPI!StrCpyW</c>
    /// for Nano Server compatibility shims (such as <c>msxml4.dll</c>).
    /// </summary>
    public static IntPtr WideStringCopyShimPointer => ComWideStringShims.StrCpyWPointer;

    /// <summary>
    /// Gets a static, process-lifetime unmanaged <c>stdcall</c> function pointer implementing <c>SHLWAPI!StrCatW</c>
    /// for Nano Server compatibility shims (such as <c>msxml4.dll</c>).
    /// </summary>
    public static IntPtr WideStringConcatShimPointer => ComWideStringShims.StrCatWPointer;

    /// <summary>
    /// Redirects <c>CoUninitialize</c> and <c>OleUninitialize</c> Import Address Table (IAT) and delay-import
    /// entries inside the single native PE module identified by <paramref name="moduleHandle"/> to a static
    /// native W^X no-op stub (<c>ret</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Certain legacy C++/VB6 COM DLLs call an extra, unbalanced <c>CoUninitialize()</c> or <c>OleUninitialize()</c>
    /// during internal error or teardown paths, prematurely tearing down the hosting STA/MTA worker apartment while
    /// managed Runtime Callable Wrappers (RCWs) are still active on the thread.
    /// </para>
    /// <para>
    /// This method patches only <paramref name="moduleHandle"/> (inspecting <c>ole32.dll</c>, <c>combase.dll</c>,
    /// and <c>api-ms-win-core-com-l1-*</c> import descriptors) using temporary <c>PAGE_READWRITE</c> protection
    /// and restoring the original page protection afterward. Protected OS and CLR runtime modules are rejected.
    /// </para>
    /// </remarks>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of the isolated worker COM DLL to patch.</param>
    /// <returns>The number of IAT/delay-import slots redirected in <paramref name="moduleHandle"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="moduleHandle"/> is zero or not a loaded PE module base address.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="moduleHandle"/> refers to a protected OS or CLR module.</exception>
    public static int SuppressUninitializeImports(IntPtr moduleHandle)
        => NanoServerOle2Shim.SuppressUninitializeImports(moduleHandle);

    /// <summary>
    /// Restores any <c>CoUninitialize</c> and <c>OleUninitialize</c> IAT/delay-import slots previously redirected
    /// in <paramref name="moduleHandle"/> by <see cref="SuppressUninitializeImports"/>.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address whose suppressed imports should be restored.</param>
    /// <returns>The number of IAT/delay-import slots restored, or <c>0</c> if the module had no suppressed slots.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="moduleHandle"/> is zero.</exception>
    public static int RestoreUninitializeImports(IntPtr moduleHandle)
        => NanoServerOle2Shim.RestoreUninitializeImports(moduleHandle);

    /// <summary>
    /// Atomically clears static COM interface pointer slots (<c>IUnknown*</c>) inside writable, non-executable
    /// sections (<c>.data</c>/<c>.bss</c>) of <paramref name="moduleHandle"/> and calls <c>Marshal.Release</c>
    /// on each non-zero pointer found.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of a non-protected COM DLL.</param>
    /// <param name="rvas">Relative virtual addresses of static pointer slots to clear and release.</param>
    /// <returns>The number of non-zero interface pointers released.</returns>
    public static int ReleaseStaticInterfaceSlots(
        IntPtr moduleHandle,
        uint[] rvas)
        => ComModuleMemoryHelper.ReleaseStaticInterfaceSlots(moduleHandle, rvas);

#if NET10_0_OR_GREATER
    /// <summary>
    /// Atomically clears static COM interface pointer slots (<c>IUnknown*</c>) inside writable, non-executable
    /// sections (<c>.data</c>/<c>.bss</c>) of <paramref name="moduleHandle"/> and calls <c>Marshal.Release</c>
    /// on each non-zero pointer found.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of a non-protected COM DLL.</param>
    /// <param name="rvas">Relative virtual addresses of static pointer slots to clear and release.</param>
    /// <returns>The number of non-zero interface pointers released.</returns>
    public static int ReleaseStaticInterfaceSlots(
        IntPtr moduleHandle,
        ReadOnlySpan<uint> rvas)
        => ComModuleMemoryHelper.ReleaseStaticInterfaceSlots(moduleHandle, rvas);
#endif

    /// <summary>
    /// Verifies a Visual Basic 6 <c>Declare Function</c> import thunk (<c>0xA1 &lt;abs32&gt;</c>) and its expected
    /// ASCII DLL and procedure name literals inside a mapped 32-bit PE32 module, validates that the resolved
    /// function-pointer cache slot resides in a writable non-executable section of <paramref name="moduleHandle"/>,
    /// atomically redirects the slot to <paramref name="replacementFunction"/>, and returns the previous pointer.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of a non-protected 32-bit PE32 VB6 module.</param>
    /// <param name="dllNameRva">RVA of the expected NUL-terminated ASCII DLL name string.</param>
    /// <param name="expectedDllName">Expected ASCII DLL name (without NUL terminator).</param>
    /// <param name="procNameRva">RVA of the expected NUL-terminated ASCII procedure name string.</param>
    /// <param name="expectedProcName">Expected ASCII procedure name (without NUL terminator).</param>
    /// <param name="thunkRva">RVA of the VB6 thunk starting with opcode <c>0xA1</c> (<c>mov eax, [slot]</c>).</param>
    /// <param name="replacementFunction">Non-zero unmanaged function pointer to store in the cache slot.</param>
    /// <returns>The function pointer previously stored in the cache slot.</returns>
    public static IntPtr RedirectVb6DeclareCacheSlot(
        IntPtr moduleHandle,
        uint dllNameRva,
        string expectedDllName,
        uint procNameRva,
        string expectedProcName,
        uint thunkRva,
        IntPtr replacementFunction)
        => ComModuleMemoryHelper.RedirectVb6DeclareCacheSlot(
            moduleHandle,
            dllNameRva,
            expectedDllName,
            procNameRva,
            expectedProcName,
            thunkRva,
            replacementFunction);

    /// <summary>
    /// Patches verified <c>StrCpyW</c> and <c>StrCatW</c> Import Address Table (IAT) slots inside a mapped
    /// PE module (such as <c>msxml4.dll</c> whose missing <c>SHLWAPI</c> wide-string imports were rewritten to
    /// <c>StrCmpW</c> for Windows Nano Server) to <see cref="WideStringCopyShimPointer"/> and
    /// <see cref="WideStringConcatShimPointer"/>. Repeated calls are idempotent.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of the non-protected target module.</param>
    /// <param name="strCpyWIatRva">RVA of the <c>StrCpyW</c> IAT slot to patch.</param>
    /// <param name="strCatWIatRva">RVA of the <c>StrCatW</c> IAT slot to patch.</param>
    /// <param name="expectedPlaceholderIatRva">RVA of the reference IAT slot (for example <c>StrCmpW</c>) whose current value must match both unpatched target slots.</param>
    public static void InstallShlwapiWideStringShims(
        IntPtr moduleHandle,
        uint strCpyWIatRva,
        uint strCatWIatRva,
        uint expectedPlaceholderIatRva)
        => ComModuleMemoryHelper.InstallShlwapiWideStringShims(
            moduleHandle,
            strCpyWIatRva,
            strCatWIatRva,
            expectedPlaceholderIatRva);

    /// <summary>
    /// Resets Visual Basic 6 (<c>MSVBVM60.dll</c>) per-apartment module-global numeric scratch ranges inside a
    /// verified 32-bit PE32 COM DLL. Returns <see langword="false"/> when the expected <c>VB5!</c> header signature
    /// is not present at <paramref name="vbHeaderRva"/>.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of a non-protected 32-bit PE32 VB6 module.</param>
    /// <param name="vbHeaderRva">RVA of the <c>VB5!</c> (<c>0x21354256</c>) project header signature.</param>
    /// <param name="apartmentOffsetImportRva">RVA of the imported <c>MSVBVM60</c> stdcall apartment-offset helper pointer slot.</param>
    /// <param name="apartmentKeyRva">RVA of the module-specific apartment key structure passed to the apartment-offset helper.</param>
    /// <param name="ranges">Writable non-executable module data ranges to zero for the current apartment.</param>
    /// <returns><see langword="true"/> when the <c>VB5!</c> header matched and all ranges were cleared; otherwise <see langword="false"/>.</returns>
    public static bool ResetVb6ApartmentScratchRanges(
        IntPtr moduleHandle,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ComModuleMemoryRange[] ranges)
        => ComModuleMemoryHelper.ResetVb6ApartmentScratchRanges(
            moduleHandle,
            vbHeaderRva,
            apartmentOffsetImportRva,
            apartmentKeyRva,
            ranges);

#if NET10_0_OR_GREATER
    /// <summary>
    /// Resets Visual Basic 6 (<c>MSVBVM60.dll</c>) per-apartment module-global numeric scratch ranges inside a
    /// verified 32-bit PE32 COM DLL. Returns <see langword="false"/> when the expected <c>VB5!</c> header signature
    /// is not present at <paramref name="vbHeaderRva"/>.
    /// </summary>
    /// <param name="moduleHandle">The loaded <c>HMODULE</c> base address of a non-protected 32-bit PE32 VB6 module.</param>
    /// <param name="vbHeaderRva">RVA of the <c>VB5!</c> (<c>0x21354256</c>) project header signature.</param>
    /// <param name="apartmentOffsetImportRva">RVA of the imported <c>MSVBVM60</c> stdcall apartment-offset helper pointer slot.</param>
    /// <param name="apartmentKeyRva">RVA of the module-specific apartment key structure passed to the apartment-offset helper.</param>
    /// <param name="ranges">Writable non-executable module data ranges to zero for the current apartment.</param>
    /// <returns><see langword="true"/> when the <c>VB5!</c> header matched and all ranges were cleared; otherwise <see langword="false"/>.</returns>
    public static bool ResetVb6ApartmentScratchRanges(
        IntPtr moduleHandle,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ReadOnlySpan<ComModuleMemoryRange> ranges)
        => ComModuleMemoryHelper.ResetVb6ApartmentScratchRanges(
            moduleHandle,
            vbHeaderRva,
            apartmentOffsetImportRva,
            apartmentKeyRva,
            ranges);
#endif
}
#pragma warning restore SA1121
