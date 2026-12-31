# 0011. Shared native memory views, dependent handles, and callback lifecycle contracts

**Status:** Accepted in 6.0.0

## Context

Managed wrappers around native libraries repeatedly reimplement four error-prone primitives:

1. Reading borrowed native UTF-8 buffers without copying while preserving the distinction between a `NULL` native pointer and a non-null zero-length buffer, and encoding NUL-terminated UTF-8 input buffers safely.
2. Keeping a parent native resource (`SafeHandle` or `IDisposable` owner) alive until every child `SafeHandle` derived from it finishes releasing.
3. Containing managed exceptions at reverse-interop callback boundaries, tracking thread-scoped reentrant callback state, and defending native `void*` user-data tokens against stale or recycled callback delivery.
4. Synchronizing callback shutdown so managed resources are not disposed or unloaded while a native thread is still executing inside a callback.

## Decision

Add zero-dependency shared memory and callback lifecycle contracts directly to `AdaskoTheBeAsT.Interop.Unmanaged` across all five target frameworks (`net11.0`, `net10.0`, `net481`, `net48`, `net472`):

- **Native UTF-8 and memory validation:**
  - `NativeUtf8View` (`readonly ref struct` with `Pointer`, `ByteLength`, `IsNull`, `IsEmpty`, `HasBytes`, `AsReadOnlySpan`, `ToStringUtf8`, `ToArray`, `CopyTo`, `SequenceEqual`, `FromNullTerminated`). `Equals`, `==`, and `!=` distinguish `IsNull` (`Pointer == 0`) from a non-null zero-length view; `SequenceEqual` compares byte content only.
  - `NativeUtf8Input` (scoped NUL-terminated UTF-8 marshaling via `WithNullTerminated` / `WithNullTerminatedAction`, `EncodeNullTerminated`, `ReadNullTerminated`, `NativeUtf8Callback<TResult>`, `NativeUtf8Action`, and `NativeUtf8Scope` on `.NET 10+`).
  - `NativeMemoryValidation` (`RequireNonZeroPointer`, `RequireValidBuffer`, `RequireBufferLength`, `RequireNullTerminatedLength`, `RequireNullTerminatedString`).
  - `DependentSafeHandle` (`SafeHandle`-derived base class that calls `DangerousAddRef` on a parent `SafeHandle`, retains a strong reference to an `IDisposable` root, releases the native child resource first, and releases the parent reference in a `finally` block).
  - Hardened `UnmanagedScratchBuffer` pointer leases with explicit `UnmanagedScratchBufferLeaseState` tracking.
- **Callback lifecycle contracts:**
  - `NativeCallbackExceptionBoundary` (`Invoke`, `Capture`, `ThrowIfCaptured`, `TryTake`) so reverse-interop callbacks never throw across native frames and record the first failure deterministically.
  - `NativeCallbackStateSlot<TState>` and `NativeCallbackStateScope<TState>` for `[ThreadStatic]` nested reentrant callback state restoration.
  - `NativeCallbackToken` (`[StructLayout(LayoutKind.Sequential)]` 64-bit generation-guarded token), `NativeCallbackTokenTable<TState>`, and `NativeCallbackLease<TState>` (`Register`, `TryAcquire`, `TryUnregister`) so stale native tokens cannot reach recycled slots and in-flight leases keep state alive during unregistration.
  - `NativeCallbackShutdownCoordinator` (`NativeShutdownState`, `NativeShutdownResult`, `NativeCallbackActivityKind`, `NativeCallbackActivityScope`) coordinating active callback barriers, ordered drain/stop/destroy steps, and reentry rejection during teardown.

## Consequences

- Consumers share one audited implementation verified against native C ABI `sizeof`/`offsetof` probes, allocation-accounting failure-injection tests, and deterministic multi-threaded shutdown tests on both x64 and Win32 x86.
- `DependentSafeHandle` guarantees child-before-parent destruction even if a child release throws, preventing native use-after-free bugs when callers dispose handles out of order.
- Callers remain responsible for passing exact native buffer lengths or bounded NUL-search limits; these helpers enforce explicit ownership contracts rather than guessing lifetimes.
