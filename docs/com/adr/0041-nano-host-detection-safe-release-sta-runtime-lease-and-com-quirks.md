# 0041. Nano Server host detection, safe COM release, STA runtime lease, and COM module memory quirks

**Status:** Accepted in 6.0.0

## Context

Registration-free COM integrations running across Desktop Windows x86 and Windows Nano Server repeatedly re-implemented four small but error-prone primitives:

1. **Nano Server host detection:** `NanoServerStaShim` already detects Windows Nano Server during module initialization, yet callers needing conditional Nano Server preload paths had to probe `Path.Combine(Environment.SystemDirectory, "win32u.dll")` directly.
2. **Safe RCW release:** Every COM session repeated an identical `ReleaseComObjectIfNeeded(object?)` helper checking OS, `null`, and `Marshal.IsComObject` before calling `Marshal.FinalReleaseComObject`.
3. **Rollback-safe STA + COM activation leases:** Callers activating private WDAC/Jet/MSXML manifests on STA worker threads had to manually coordinate `NanoServerOptions.EnsureCurrentStaThreadInitialized()`, `CoInitializeEx(COINIT_APARTMENTTHREADED)` / `OleInitialize`, optional pre-activation library preloading, `Executor.Activate(...)`, rollback on any failure, and reverse-order disposal.
4. **Module-scoped COM/VB6 memory quirks:** Legacy Delphi COM servers can leak `IUnknown*` references in static `.data`/`.bss` slots that keep DLLs alive during teardown, and VB6 ActiveX DLLs resolve `Declare Function` calls through an x86 `0xA1 <addr>` thunk pointing to a writable cached function-pointer slot that must be redirected in memory on isolated worker copies.

## Decision

Extend `AdaskoTheBeAsT.Interop.COM` without adding any cross-package dependencies:

1. **Expose `NanoServerOptions.IsNanoServerHost`:** Returns the initialized `NanoServerStaShim.IsNanoServer` detection result after `EnsureInitialized(waitForHostThread: false)`.
2. **Add `ComRuntime`:** Static helper exposing `FinalRelease(object? comObject)` and `TryFinalRelease(object? comObject)` for null-safe, platform-safe, non-COM-safe deterministic RCW release.
3. **Add `ComStaRuntimeLease`:** Thread-affine `IDisposable` lease created via `ComStaRuntimeLease.Activate(...)` (for single manifest or `ICollection<ComPathDescriptor>`), combining optional STA `CoInitializeEx` / `OleInitialize` (respecting `NanoServerOle2Shim` when active), `NanoServerOptions.EnsureCurrentStaThreadInitialized()`, an optional `beforeActivate` hook, and `Executor.Activate(...)` with full rollback on failure and deterministic reverse-order teardown on `Dispose()`.
4. **Extend `ComModuleQuirks`:**
   - `ReleaseStaticInterfaceSlots(IntPtr moduleHandle, uint[] rvas)` (plus `ReadOnlySpan<uint>` on `net8.0+`): validates the mapped PE module and writable non-executable section bounds for every RVA, atomically clears each slot to `IntPtr.Zero`, and calls `Marshal.Release` on non-zero pointers.
   - `RedirectVb6DeclareCacheSlot(...)`: validates the mapped PE32 module, verifies the expected NUL-terminated ASCII DLL and procedure names and `0xA1` thunk opcode, validates that the resolved 32-bit cache slot address lies within a writable non-executable section of `moduleHandle`, atomically writes the replacement function pointer, and returns the previous pointer.

## Consequences

- `AdaskoTheBeAsT.Interop.COM` retains zero NuGet dependencies while eliminating duplicated host probes, RCW release helpers, STA/COM rollback wrappers, and `unsafe` COM/VB6 slot patching from downstream COM interop libraries.
- Protected OS/CLR modules and out-of-bounds or non-writable RVAs fail closed before any memory mutation occurs.
