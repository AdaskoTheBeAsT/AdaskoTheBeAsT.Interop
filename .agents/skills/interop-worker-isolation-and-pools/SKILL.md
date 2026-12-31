---
name: interop-worker-isolation-and-pools
description: Architect parallel worker pools and per-worker native/COM DLL isolation using AdaskoTheBeAsT.Interop.Execution (ExecutionWorkerPool, LeasedExecutionSessionFactory, VersionedResourceProvider, ExecutionBudgetGate, ExecutionPipelineCoordinator) and AdaskoTheBeAsT.Interop.Unmanaged (IsolatedLibrarySet, WorkerSlotAllocator, PeImageEditor, LoadedModuleMemory, LargeAddressAware). Use when scaling stateful/non-thread-safe native or COM DLLs across concurrent requests or adding backpressure, recycling, and hot-swappable native snapshots.
user-invocable: true
disable-model-invocation: false
license: MIT
---

# Stateful Native/COM Worker Isolation & Execution Pools

## Goal

Scale single-threaded or stateful native/COM engines (global `.data`/`.bss` variables, Fortran `COMMON` blocks and I/O units, Delphi unit globals, adjacent `.ini`/data files, or thread-affine COM coclasses) safely across concurrent requests with bounded queues, deterministic session recycling, hot-swappable resource snapshots, and zero cross-worker corruption.

## Package Selection Decision Matrix

| Need | Package & Primary APIs |
| --- | --- |
| Dedicated FIFO thread / pool owning one `TSession` per thread, automatic recycle after *N* ops or failure, pooled `ValueTask` (`ExecuteValueAsync`), deadlines, OpenTelemetry | `AdaskoTheBeAsT.Interop.Execution` (`ExecutionWorker<TSession>`, `ExecutionWorkerPool<TSession>`, `LeasedExecutionSessionFactory<TSession, TLease>`) |
| DI registration, `IExecutionDispatcher<TSession>` forwarding, Generic Host `IHostedService`, `IHealthCheck`, `ExecutionPoolConfiguration.ConfigureStaPool` | `Execution.DependencyInjection` + `Execution.Hosting` |
| Minimal API `ProblemDetails` (`400`/`499`/`503` + `Retry-After`), NativeAOT `/api/diagnostics`, `/healthz` + `/readyz` | `Execution.AspNetCore` |
| Concurrency + byte-memory admission control, whole-pipeline drained shutdown, hot-swappable ref-counted native snapshots (e.g. compiled rule sets / catalogs) | `Execution` (`ExecutionBudgetGate`, `ExecutionPipelineCoordinator`, `VersionedResourceProvider<T>`) |
| Per-worker isolated DLL graphs, PE32/PE32+ import/delay-import/export rewriting, companion `.ini`/data staging, bounded slot + generation tracking | `AdaskoTheBeAsT.Interop.Unmanaged` (`IsolatedLibrarySet`, `WorkerSlotAllocator`, `PeImageEditor`) |
| Verified runtime IAT redirection or `.data`/`.bss` scratch wiping on a loaded module | `AdaskoTheBeAsT.Interop.Unmanaged` (`LoadedModuleMemory.VerifyIdentity`, `RedirectImportFunction` / `RedirectImportOrdinal`, `ClearWritableBytesAtRva`) |
| 4 GiB virtual address space for 32-bit `win-x86` hosts on 64-bit Windows without `editbin.exe` | `AdaskoTheBeAsT.Interop.Unmanaged` MSBuild property `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` |

## Workflow

### 1. Decide whether per-worker DLL isolation is required
- **Stateless or handle-per-session native DLL (e.g. modern C/Rust):** Load once via `UnmanagedLibrary.LoadAndBind` or `ProcessPinnedLibrary<TApi>` and share the read-only binding across workers.
- **Stateful DLL with mutable globals, Fortran `COMMON` blocks, shared runtime I/O tables (`DFORRT.dll`), or adjacent writable config files:** Isolate per worker using `WorkerSlotAllocator` + `IsolatedLibrarySet`:
  1. Allocate a single `WorkerSlotAllocator(maxExclusive: maxSlots, preferThreadStickySlot: true)` per isolation namespace.
  2. Pass `slotLease.SlotIndex` as `WorkerIndex` and `slotLease.Generation` as `Generation` into `IsolatedLibrarySetOptions` so recycled sessions never collide with slow-unloading files.
  3. Include shared companion runtime DLLs (e.g. Fortran/Delphi runtime DLLs) in `Modules` with `AlwaysRenameWithWorkerSuffix = true` and `RewriteExportModuleName = true` (and `RewriteDelayImports = true` when delay-loaded) so `IsolatedLibrarySet` discovers PE import dependencies and rewrites them before `DllMain` runs.
  4. Stage adjacent `.ini`/table/catalog files via `CompanionFiles` (or `CompanionDirectories`).
  5. If legacy native code uses short ASCII `MAX_PATH` buffers, set `RequireAsciiWorkerPaths = true` and `MaxWorkerFilePathLength = 240`, using a short `IsolationRootDirectory` (e.g. `C:\w`).
  6. Call `IsolatedLibrarySet.SweepStaleWorkerDirectories(isolationRoot)` at startup to clean orphaned directories from prior hard crashes.

### 2. Bind leases to sessions with `LeasedExecutionSessionFactory<TSession, TLease>`
Never hand-roll a `ConcurrentDictionary<TSession, TLease>` in DI setup. Use the built-in leased factory overloads (`AddExecutionWorkerPoolHostedService<TSession, TLease>` or `AddExecutionWorkerPool<TSession, TLease>`):

```csharp
builder.Services.AddExecutionWorkerPoolHostedService<WorkerSession, WorkerSlotLease>(
    acquireLease: (_, ctx, _) => slotAllocator.Acquire(preferredSlot: ctx.WorkerIndex),
    createSession: (_, lease, ctx, _) => WorkerSession.Create(isolationRoot, ctx.WorkerIndex, lease),
    configure: (_, options) => ExecutionPoolConfiguration.ConfigureStaPool(
        options,
        new ExecutionStaPoolOptions
        {
            Name = "NativeEnginePool",
            WorkerCount = 4,
            QueueCapacity = 64,
            MaxOperationsPerSession = 500,
            MaxStackSize = 4 * 1024 * 1024,
            RejectReentrantCalls = true,
            OnWorkerThreadStart = StaWorkerHooks.VerifyNativeStaOnWindows,
            CreateWorkerThreadScope = StaWorkerHooks.EnterOleStaScopeOnWindows,
        }));
```

If `createSession` throws, `LeasedExecutionSessionFactory` automatically disposes the `WorkerSlotLease`; on session recycle or shutdown, it disposes `TSession` on the owning worker thread first and always releases `WorkerSlotLease` in `finally`.

### 3. Add hot-swappable snapshots, budgets, and pipeline teardown when needed
- **Hot-swappable native snapshots (compiled rules, ML models, catalogs):** wrap the native handle in `VersionedResourceProvider<T>` and acquire per-request `using var lease = provider.Acquire();` (or lock-free `TryAcquireIfChanged`) so old native handles are disposed deterministically only after the last in-flight request completes.
- **Memory & concurrency admission gating:** guard large payload requests with `ExecutionBudgetGate` (`if (!gate.TryAcquire(estimatedBytes, out var budget)) { /* fail fast with 503 */ } using (budget) { ... }`) so memory-hungry native calls fail fast with backpressure instead of OOMing.
- **Whole-pipeline shutdown:** wrap multi-stage native pipelines in `ExecutionPipelineCoordinator` (`TryEnter` / `ShutdownAsync(ExecutionShutdownMode.CancelPending)`), and coordinate async native callbacks with `NativeCallbackShutdownCoordinator`.
- **Reentrancy prevention:** set `RejectReentrantCalls = true` on `ExecutionWorkerOptions` / `ExecutionWorkerPoolOptions` / `ExecutionStaPoolOptions` so a session cannot deadlock by dispatching back into its own single-threaded worker.

### 4. Verify runtime isolation and recycling
1. Verify each worker loads a distinct module `BaseAddress` / path (`UnmanagedLibrary.BaseAddress` or `ComModuleDiagnostics.VerifyInstanceModule`).
2. Exercise concurrent requests across all workers and confirm `MaxOperationsPerSession` recycling releases slots (`slotAllocator.AvailableCount`) and cleans temporary worker directories.
3. For `win-x86` apps with `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>`, confirm the built `.exe` apphost has `IMAGE_FILE_LARGE_ADDRESS_AWARE` (`0x0020`) stamped.

## Guardrails

- Pass **synchronous delegates only** into `ExecuteAsync` / `ExecuteValueAsync` — never `async` lambdas that yield off the dedicated worker thread.
- Await each `ValueTask` from `ExecuteValueAsync` **exactly once**; use `ExecuteAsync` if the task must be shared or awaited multiple times.
- Always pair `LoadedModuleMemory` RVA writes (`ClearWritableBytesAtRva` / `WriteVerifiedBytesAtRva`) with `LoadedModuleMemory.VerifyIdentity(...)` (or pass the expected `LoadedModuleIdentity`) so an unexpected vendor DLL upgrade fails closed instead of corrupting memory.
- Remember that execution timeouts bound the caller's wait; they cannot forcibly kill a hung native call (use `recycleSessionOnFailure: true` and cooperative cancellation where the native API supports it).
