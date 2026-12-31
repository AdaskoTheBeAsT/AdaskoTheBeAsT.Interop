# 0014. Reusable process-pinned isolated sets, pointer-sized RVA helpers, and extended fixed-buffer byte strings

**Status:** Accepted in 6.0.0

## Context

Production adoption of `AdaskoTheBeAsT.Interop.Unmanaged` across multi-worker native integrations surfaced three ergonomic and lifecycle gaps:

1. **Process-pinned `IsolatedLibrarySet` reuse and per-module provenance pinning:** `IsolatedLibrarySet` supports `PinModulesForProcessLifetime = true` for legacy DLLs with unsafe `DLL_PROCESS_DETACH` handlers, but disposing a pinned set retained its companion-module and worker-directory reservations without offering a way to reuse the pinned handles when a worker session recycles on the same slot. Separately, `IsolatedLibrarySet.PreflightPrepareModules` constructed a single default `PeImageValidationOptions.ForCurrentProcessArchitecture()`, preventing callers from pinning `ExpectedFileLength` (or custom validation options) per module.
2. **Pointer-sized in-memory RVA reads/writes/exchanges:** Callers patching native TLS template pointers or verified IAT slots via `LoadedModuleMemory` had to manually call `Marshal.ReadIntPtr` / `Marshal.Copy` and pack `BitConverter.GetBytes` or `MemoryMarshal.Write` buffers before calling `WriteVerifiedBytesAtRva`.
3. **Extended fixed-buffer encodings and opt-in truncation in `NativeByteString`:** `NativeByteString` provided `ReadNullTerminatedLatin1` without a matching `WriteNullTerminatedLatin1`, had no fixed-buffer UTF-8 or UTF-16 (`wchar_t`) helpers, and always threw on overlong input even when a native C struct explicitly defines a truncated fixed-width string field.

## Decision

1. **Per-Module Validation & Reusable Process-Pinned `IsolatedLibrarySet` Leases:**
   - Add `PeImageValidationOptions? ValidationOptions { get; init; }` to `IsolatedModuleSpecification`, defaulting to `PeImageValidationOptions.ForCurrentProcessArchitecture()`.
   - Add `IsolatedLibrarySet.GetOrCreatePinned(IsolatedLibrarySetOptions options)` (plus `IsProcessPinned` and `IsSharedPinnedInstance`).
   - Require `options.PinModulesForProcessLifetime == true`. Cache the underlying pinned worker set by normalized worker directory with failed-entry eviction (matching `PinnedLibraryCache`), verify `SourceDirectory` and module definitions on reuse, enforce original owning-thread affinity when `EnforceOwningThreadAffinity == true`, and return an independent `IsolatedLibrarySet` lease whose `Dispose()` marks only the lease disposed without unloading modules or freeing reservations.
   - Keep `IsolatedLibrarySet.Create(options)` semantics unchanged.
2. **Pointer-Sized `LoadedModuleMemory` RVA Helpers:**
   - Add `ReadPointerAtRva`, `WriteVerifiedPointerAtRva`, and `ExchangeWritablePointerAtRva` (for both `SafeLibraryHandle` and `UnmanagedLibrary`).
   - All three enforce `LoadedModuleIdentity` verification and mapped PE section bounds for `IntPtr.Size` bytes; `ExchangeWritablePointerAtRva` additionally requires a writable, non-executable section (`.data`/`.bss`) and performs an atomic `Interlocked.Exchange`.
3. **Extended `NativeByteString` Encodings & Truncating Overloads:**
   - Add binary-compatible `bool truncate` overloads for `WriteNullTerminatedAscii`.
   - Add `WriteNullTerminatedLatin1`, `WriteNullTerminatedUtf8`, `TryWriteNullTerminatedUtf8`, `ReadNullTerminatedUtf8`, `WriteNullTerminatedUtf16`, and `ReadNullTerminatedUtf16` (array/slice overloads across all TFMs, plus `Span` overloads on `net10.0+`).
   - Keep strict fail-closed validation (rejecting embedded NULs, out-of-range code points, and invalid UTF-8) and ensure truncating UTF-8/UTF-16 writes never split multi-byte UTF-8 sequences or UTF-16 surrogate pairs.

## Consequences

- Pinned worker sessions can recycle cleanly through `IsolatedLibrarySet.GetOrCreatePinned` without leaking reservations or duplicating `PinnedLibraryCache` + `PeImageEditor` orchestration.
- Callers patching native pointers or fixed C struct buffers eliminate ad-hoc `BitConverter`, `MemoryMarshal`, and `unsafe` pointer arithmetic while preserving provenance checks and multi-TFM parity.
