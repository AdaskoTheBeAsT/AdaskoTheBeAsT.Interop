# 0015. Process-wide native runtime ownership, rollback cleanup, pinned libraries, scoped string/BSTR helpers, and extended `[NativeApi]` generation

**Status:** Accepted in 6.0.0

## Context

Consolidating native interop infrastructure across `WkHtmlToX` and multi-DLL desktop/service consumers highlighted three remaining areas where callers still wrote repetitive, error-prone plumbing outside `AdaskoTheBeAsT.Interop.Unmanaged` and `AdaskoTheBeAsT.Interop.Unmanaged.Generators`:

1. **Process-global native runtime lifecycle:** Native runtimes with process-global non-reentrant state (such as Qt/wkhtmltox) require (a) exclusive single-owner admission with permanent process-poisoning when initialization or teardown fails, (b) deterministic multi-step rollback/teardown that preserves both the primary exception and every cleanup exception, and (c) a process-lifetime pinned module slot that loads and binds one canonical module path once and rejects conflicting paths.
2. **Scoped string & BSTR marshaling:** Native APIs frequently accept two NUL-terminated UTF-8 strings in one call (e.g., setting name + value), NUL-terminated ASCII / Latin-1 / UTF-16 `const char*` / `const wchar_t*` pointers, caller-allocated native UTF-8 buffers, or OLE `BSTR` pointers requiring deterministic `Marshal.FreeBSTR`.
3. **Ergonomic `[NativeApi]` / `[NativeExport]` generation:** Real-world native headers routinely expose exports with blittable `ref`/`out`/`in`/`ref readonly` parameters, Win32/POSIX `SetLastError` capture, symbol names matching the C# method name or platform-specific alternate symbol names, and optional UTF-8 `const char*` inputs where opting into `[NativeUtf8]` removes repetitive `NativeUtf8Input` wrapper boilerplate while keeping raw-ABI strictness as the default.

## Decision

1. **Process-Global Lifecycle Primitives (`AdaskoTheBeAsT.Interop.Unmanaged`):**
   - Add `NativeRuntimeOwnership` (`Acquire`, `TryAcquire`, `AcquireLease`, `IsOwnedBy`, `Release`, `Poison`, `IsOwned`, `IsPoisoned`, `PoisonCause`) and disposable `NativeRuntimeOwnershipLease`.
   - Add `NativeCleanup` (`Attempt(Action, ICollection<Exception>)` and `ThrowIfFailed(IReadOnlyCollection<Exception>, Exception? primaryFailure = null, string? message = null)`).
   - Add `ProcessPinnedLibrary<TBinding>` (`GetOrLoad`, `TryGetBinding`, `IsLoaded`, `LoadedPath`, `Library`, `Binding`) and non-generic `ProcessPinnedLibrary` (`GetOrLoad`, `TryGetLibrary`) built on atomic `UnmanagedLibrary.LoadAndBind`.
2. **Scoped String & BSTR Helpers (`AdaskoTheBeAsT.Interop.Unmanaged`):**
   - Extend `NativeUtf8Input` with `WriteNullTerminated(string, byte*, int)` and 2-string `InvokeWithNullTerminated` overloads paired with `NativeUtf8PairCallback<TState, TResult>` and `NativeUtf8PairAction<TState>`.
   - Extend `NativeByteString` (`NativeByteString.Scoped.cs`) with `InvokeWithNullTerminatedAscii`, `InvokeWithNullTerminatedLatin1`, and zero-allocation pinned `InvokeWithNullTerminatedUtf16` (value-returning and void overloads) paired with `NativeByteStringCallback<TState, TResult>`, `NativeByteStringAction<TState>`, `NativeUtf16Callback<TState, TResult>`, and `NativeUtf16Action<TState>`.
   - Add `ScopedBStr` (`ref struct`) with `Null`, `Pointer`, `IsNull`, `FromManaged`, `Attach`, `ToManagedString`, `Detach`, and idempotent `Dispose()`.
3. **Extended `[NativeApi]` / `[NativeExport]` Generation (`Unmanaged` + `Unmanaged.Generators`):**
   - Add `SetLastError` on `NativeApiAttribute` (default for the class) and `NativeExportAttribute` (per-method override): modern .NET clears and captures `Marshal.GetLastSystemError()` into `Marshal.SetLastPInvokeError(...)`; `.NET Framework` emits `[UnmanagedFunctionPointer(..., SetLastError = true)]`.
   - Add parameterless `NativeExportAttribute()` (defaulting export symbol name to the declaring C# method name) and `AlternateNames` fallback chains resolved in order via `TryGetExport` (deduplicated and validated against null/empty/NUL entries).
   - Support blittable `ref`, `out`, `in`, and `ref readonly` parameters (`fixed` + `Unsafe.AsRef(in ...)` on modern .NET; `ref`/`out`/`in` parameters on generated unmanaged delegates on `.NET Framework`).
   - Add opt-in `[NativeUtf8]` (`NativeUtf8Attribute`) for by-value `string` / `string?` parameters on `[NativeExport]` methods, marshaled strictly through `NativeUtf8Input` (`RentNullTerminated` on modern .NET; `GetNullTerminatedByteCount` + `WriteNullTerminated` pinned `byte[]?` on `.NET Framework`), while preserving `ATI0015` rejection for unannotated `string` parameters and any `ref`/`out`/`in` or non-string `[NativeUtf8]` usage.

## Consequences

- Raw-ABI strictness remains the default for `[NativeApi]`/`[NativeExport]`: unannotated `string` parameters, `bool`, managed references, and `[MarshalAs]` continue to fail compilation with `ATI0001`–`ATI0019`.
- Consumers migrating from hand-written `DllImport` / delegate wrappers (such as `WkHtmlToX` and multi-vendor native calculation hosts) can adopt `[NativeApi]` directly even for APIs with `ref`/`out`/`in` structs, `SetLastError`, alternate symbol names, and `const char*` UTF-8 inputs.
- Both modern .NET (`net10.0`, `net11.0`) and `.NET Framework` (`net472`, `net48`, `net481`) keep full behavioral parity across all generated bindings and runtime helpers.
