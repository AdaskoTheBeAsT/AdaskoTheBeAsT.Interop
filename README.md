# AdaskoTheBeAsT.Interop

> A focused .NET interop monorepo for dedicated-thread execution, Windows STA/COM threading, native library isolation, and registration-free COM workloads.

**Consolidated repository:** This repository hosts four independent package families (eight NuGet packages), each preserving its own package ID, assembly name, public namespace, and target framework matrix, published together under unified `vX.Y.Z` releases starting at `6.0.0`.

[![NuGet Execution](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Execution.svg?label=Execution&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution/)
[![NuGet DI](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Execution.DependencyInjection.svg?label=Execution.DI&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.DependencyInjection/)
[![NuGet Hosting](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Execution.Hosting.svg?label=Execution.Hosting&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.Hosting/)
[![NuGet AspNetCore](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Execution.AspNetCore.svg?label=Execution.AspNetCore&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.AspNetCore/)
[![NuGet Threading](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Threading.svg?label=Threading&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Threading/)
[![NuGet Unmanaged](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Unmanaged.svg?label=Unmanaged&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Unmanaged/)
[![NuGet Unmanaged Generators](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.Unmanaged.Generators.svg?label=Unmanaged.Generators&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Unmanaged.Generators/)
[![NuGet COM](https://img.shields.io/nuget/v/AdaskoTheBeAsT.Interop.COM.svg?label=COM&logo=nuget)](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.COM/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](./LICENSE)
![TFMs](https://img.shields.io/badge/TFMs-net11.0%20%7C%20net10.0%20%7C%20net4.7.2%E2%80%93net4.8.1-512BD4?logo=dotnet)
![Warnings](https://img.shields.io/badge/warnings--as--errors-on-green)
![Deterministic](https://img.shields.io/badge/deterministic%20build-on-blue)

## 🔬 Code quality — SonarCloud

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=coverage)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=coverage)
[![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=sqale_rating)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=sqale_rating)
[![Reliability Rating](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=reliability_rating)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=reliability_rating)
[![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=security_rating)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=security_rating)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=bugs)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=bugs)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=vulnerabilities)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=vulnerabilities)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=code_smells)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=code_smells)
[![Duplicated Lines (%)](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=duplicated_lines_density)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=duplicated_lines_density)
[![Technical Debt](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=sqale_index)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=sqale_index)
[![Lines of Code](https://sonarcloud.io/api/project_badges/measure?project=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=ncloc)](https://sonarcloud.io/component_measures?id=AdaskoTheBeAsT_AdaskoTheBeAsT.Interop&metric=ncloc)

---

## Why `AdaskoTheBeAsT.Interop` vs. Microsoft Native Interop (`[DllImport]` and `[LibraryImport]`)

Microsoft ships two built-in native interop mechanisms: classic runtime P/Invoke (**`[DllImport]`**) and modern source-generated P/Invoke (**`[LibraryImport]`**, `.NET 7+`). Both excel at calling **stateless, fixed-name OS or single-instance C libraries**.

Production native and COM integrations quickly run into problems that neither `[DllImport]` nor `[LibraryImport]` addresses: runtime-configured library paths, stateful legacy DLLs that must be isolated per worker, deterministic unloading/recycling, shared code across `.NET Framework` and `.NET 10/11`, zero-allocation callbacks, FPU/error-dialog corruption, dedicated STA/worker threads, and registration-free COM on Windows Nano Server.

| Capability / Problem | Microsoft `[DllImport]` (Runtime P/Invoke) | Microsoft `[LibraryImport]` (Source-Generated P/Invoke) | `AdaskoTheBeAsT.Interop` Suite |
| --- | --- | --- | --- |
| **Target frameworks** | `.NET Framework` and modern `.NET` | **Modern `.NET 7+` only** (unavailable on `.NET Framework`) | **Single declaration across `net11.0`, `net10.0`, and `net472`–`net481`** (`[NativeApi]` emits `delegate* unmanaged[...]` on modern `.NET` and cached `[UnmanagedFunctionPointer]` delegates on `.NET Framework`). |
| **Dispatch & AOT / Trimming** | Runtime IL marshaling stubs; reflection/marshaling can break NativeAOT & trimming | Compile-time stubs; NativeAOT & trimming friendly | **Compile-time `[NativeApi]` source generator** (`Unmanaged.Generators`, dev-only analyzer, zero Roslyn runtime deployment); direct unmanaged function pointers on modern `.NET`; NativeAOT & trimming safe. |
| **Library binding model** | Static compile-time DLL name; **one process-global instance** | Static compile-time DLL name; `SetDllImportResolver` is still assembly/name-scoped, not per-instance | **Instance-bound** (`UnmanagedLibrary` + `[NativeApi]`): bind multiple independent library handles simultaneously with explicit lifetime and `GC.KeepAlive` protection. |
| **Multiple isolated copies of stateful native DLLs** | Not supported (OS loader returns the same `HMODULE`) | Not supported | **`IsolatedLibrarySet` + `WorkerSlotAllocator` + `PeImageEditor`**: stages isolated per-worker DLL graphs and companion files with verified PE32/PE32+ import rewriting so stateful native engines scale across parallel workers. |
| **Runtime path & RID discovery** | OS loader search order only | Manual `NativeLibrary.SetDllImportResolver` boilerplate | **`NativeLibraryPathResolver`** (RID-aware probing, config-driven paths, explicit `LoadLibraryEx` search flags) and **`ProcessPinnedLibrary`**. |
| **Optional / version-probed vendor exports** | Fails lazily with `EntryPointNotFoundException` when called | Same | **`[NativeExport(..., Optional = true)]`** emits `Has<Method>` capability properties + `TryGetExport`, validated up front via `UnmanagedLibrary.LoadAndBind<TBinding>`. |
| **Deterministic unload & recycling** | Cannot unload loaded modules | Cannot unload without bypassing `[LibraryImport]` and hand-writing `NativeLibrary` wrappers | Explicit `SafeLibraryHandle` / `UnmanagedLibrary` disposal, `PinnedLibraryCache`, and automatic session recycling after *N* calls or failures via `ExecutionWorker<TSession>`. |
| **Compile-time ABI & string/buffer hygiene** | Silent runtime marshaling pitfalls (`bool`, `char`, `LayoutKind.Auto`, hidden heap allocations) | Strict blittability + custom marshallers (requires manual marshaller boilerplate for stackalloc/pooled ANSI or UTF-8) | Strict raw-ABI diagnostics (**`ATI0001`–`ATI0019`**), `CLong`/`CULong`, zero-alloc stackalloc-with-pool-fallback **`[NativeUtf8]` / `[NativeUtf16]` / `[NativeAnsi]`** (`CP_ACP`), `NativeByteString`, `ScopedBStr` / `ScopedAnsiBStr`, and `UnmanagedScratchBuffer`. |
| **Reverse-interop callbacks (native -> managed)** | Manual delegate pinning, `GCHandle` allocations, native crashes on escaped exceptions, teardown races | Same (plus `[UnmanagedCallersOnly]` requires manual state passing and pooling) | **`DelegatePin`**, **`NativeCallbackStatePool<T>`** (0 B steady-state pooling), **`NativeCallbackTokenTable<T>`**, **`NativeCallbackExceptionBoundary`**, and **`NativeCallbackShutdownCoordinator`**. |
| **Native execution guards & legacy binary fixes** | None | None | **`NativeExecutionGuard.EnterFrame()`** (masks x87/SSE FPU control-word corruption and Windows error popups), **`LoadedModuleMemory`** (runtime IAT redirection / verified RVA patching), and opt-in `win-x86` **`LargeAddressAware`** apphost stamping. |
| **Dedicated thread affinity, STA pumping & worker pools** | None (runs on arbitrary thread-pool threads) | None | **`Execution`** (`ExecutionWorker` / `ExecutionWorkerPool`, FIFO channels, pooled `ValueTask`, bounded queues, deadlines, DI/Hosting/HealthChecks/AspNetCore, OpenTelemetry) + **`Threading`** (Windows STA scheduler, `StaApartment`, `StaYield`, culture/LCID hygiene, named mutexes). |
| **Registration-free COM & Nano Server 2025** | Outside P/Invoke scope; built-in COM / `[GeneratedComInterface]` relies on registry or OS SxS (`sxs.dll`) | Outside P/Invoke scope | **`AdaskoTheBeAsT.Interop.COM`**: registration-free `ActCtx` scopes, `ComClassFactory`, `ScopedComInstance<T>`, `ComManifestRewriter`, `IErrorInfo`/VB6 diagnostics, and automatic in-process `DllGetClassObject` + W^X STA shims on **Windows Nano Server 2025**. |

### What This Set of Libraries Solves Together

- **`Unmanaged` + `Unmanaged.Generators`** replace hand-rolled `NativeLibrary`/`LoadLibraryEx`/`Marshal.GetDelegateForFunctionPointer` boilerplate with compile-time, instance-bound, zero-allocation raw-ABI bindings, per-worker DLL isolation, callback lifecycle safety, and FPU/error-mode guards across `.NET Framework` and `.NET 10/11`.
- **`Execution`** wraps any thread-affine native or COM session in a dedicated worker or worker pool with FIFO ordering, backpressure, deadlines, automatic recycling, ASP.NET Core / Generic Host integration, and OpenTelemetry observability.
- **`Threading`** provides dedicated Windows STA scheduling, cooperative message pumping, Win32 locale/culture hygiene, named cross-process mutexes, and linked-deadline task timeouts.
- **`COM`** runs legacy and vendor COM DLLs without `regsvr32` or global registry state, including headless Windows Nano Server 2025 containers where Side-by-Side activation is absent.

> **When Microsoft built-ins are enough:** If you only call stateless OS APIs or a single fixed-name native library with simple signatures on modern `.NET`, stick with `[LibraryImport]` (or `[DllImport]` on `.NET Framework`). Reach for `AdaskoTheBeAsT.Interop` when lifetime, isolation, multi-TFM parity, callback safety, threading, or registration-free COM matter.

---

## 📦 Package Families

| Family | Package(s) | Version | Release Tag | Platforms | Documentation |
| --- | --- | --- | --- | --- | --- |
| **Execution** | [`AdaskoTheBeAsT.Interop.Execution`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution/)<br/>[`AdaskoTheBeAsT.Interop.Execution.DependencyInjection`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.DependencyInjection/)<br/>[`AdaskoTheBeAsT.Interop.Execution.Hosting`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.Hosting/)<br/>[`AdaskoTheBeAsT.Interop.Execution.AspNetCore`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.AspNetCore/) (`net11.0;net10.0`) | `6.0.0` | `vX.Y.Z` | Cross-platform (STA on Windows) | [Execution Family](#execution-family-600), [`CHANGELOG.md`](./CHANGELOG.md), [`docs/adr/`](docs/adr/README.md) |
| **Unmanaged** | [`AdaskoTheBeAsT.Interop.Unmanaged`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Unmanaged/)<br/>[`AdaskoTheBeAsT.Interop.Unmanaged.Generators`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Unmanaged.Generators/) (analyzer) | `6.0.0` | `vX.Y.Z` | Windows, Linux, macOS | [Unmanaged Family](#unmanaged-family-600), [`docs/unmanaged/README.md`](docs/unmanaged/README.md), [`docs/unmanaged/generators.md`](docs/unmanaged/generators.md), [`CHANGELOG.md`](docs/unmanaged/CHANGELOG.md), [`MIGRATION.md`](docs/unmanaged/MIGRATION.md) |
| **Threading** | [`AdaskoTheBeAsT.Interop.Threading`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Threading/) | `6.0.0` | `vX.Y.Z` | Windows (portable timeout/affinity subset on Linux) | [Threading Family](#threading-family-600), [`docs/threading/README.md`](docs/threading/README.md), [`CHANGELOG.md`](docs/threading/CHANGELOG.md), [`MIGRATION.md`](docs/threading/MIGRATION.md) |
| **COM** | [`AdaskoTheBeAsT.Interop.COM`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.COM/) | `6.0.0` | `vX.Y.Z` | Windows (`AnyCPU` managed library; Nano Server 2025 fallback) | [COM Family](#com-family-600), [`docs/com/README.md`](docs/com/README.md), [`CHANGELOG.md`](docs/com/CHANGELOG.md), [`MIGRATION.md`](docs/com/MIGRATION.md) |

See [`CHANGELOG.md`](./CHANGELOG.md) (and each family's changelog linked above) for full release notes and version history.

### ⬇️ Install

```powershell
# Execution family
dotnet add package AdaskoTheBeAsT.Interop.Execution
dotnet add package AdaskoTheBeAsT.Interop.Execution.DependencyInjection
dotnet add package AdaskoTheBeAsT.Interop.Execution.Hosting
dotnet add package AdaskoTheBeAsT.Interop.Execution.AspNetCore

# Companion interop packages (zero cross-family dependencies)
dotnet add package AdaskoTheBeAsT.Interop.Threading
dotnet add package AdaskoTheBeAsT.Interop.Unmanaged
dotnet add package AdaskoTheBeAsT.Interop.Unmanaged.Generators
dotnet add package AdaskoTheBeAsT.Interop.COM
```

Symbols ship as `.snupkg` with Source Link and embedded untracked sources so you can step straight into library code from your debugger.

### 🗺️ Target framework matrix

| TFM | Status | Notes |
| --- | :-: | --- |
| `net11.0` | ✅ | Primary target across all runtime packages; in-box `System.Threading.Channels` + `System.Diagnostics.DiagnosticSource`. |
| `net10.0` | ✅ | Primary LTS target across all runtime packages. |
| `net481` | ✅ | Windows desktop (`Execution`, `DependencyInjection`, `Hosting`, `Threading`, `Unmanaged`, `COM`); `System.Threading.Channels` + `System.Diagnostics.DiagnosticSource` via NuGet + `IsExternalInit` polyfill where needed. |
| `net48` | ✅ | Same as above. |
| `net472` | ✅ | Same as above. |

- `AdaskoTheBeAsT.Interop.Execution.AspNetCore` targets `net11.0` and `net10.0` (`Microsoft.AspNetCore.App`).
- `AdaskoTheBeAsT.Interop.Unmanaged.Generators` ships as a `netstandard2.0` development-only Roslyn analyzer under `analyzers/dotnet/cs/` (zero runtime deployment).
- **Removed in 3.0.0:** `net8.0` and `net9.0` ([2.x to 3.0.0 migration guide](docs/migration-3.0.0.md)).
- **Removed in 2.0.0:** `net462`, `net47`, and `net471` ([1.0.x to 2.0.0 migration guide](docs/migration-2.0.0.md)).

CI enables `TreatWarningsAsErrors=true`, `ContinuousIntegrationBuild=true`, and `Deterministic=true`.

---

## Execution Family (`6.0.0`)

### 👋 Hello, interop friend

Interop code is fun, right up until it *isn't*. You know the signs:

- 🧬 a native library that secretly wants thread affinity
- 🏢 a COM component that quietly insists on STA + message pumping
- 🧸 an engine that loses its mind if two threads touch it at once
- ♻️ a workload that needs explicit load / unload / recycle, not "hope the process survives"

`AdaskoTheBeAsT.Interop.Execution` is the reusable boilerplate you keep rewriting in every project: a dedicated worker thread (or a pool of them), a session it owns, a queue in front of it, and all the cancellation / disposal / telemetry plumbing that *should* just be a library by now. 📦

And now it is. ✨

### ✨ Highlights

- **Pooled ValueTask path.** `ExecuteValueAsync` reuses `IValueTaskSource<T>` work items on every supported TFM, including `net472`, avoiding a per-request source/Task allocation when a pooled item is available. This is not a guarantee of zero total allocations. ([Completion contract](docs/adr/0010-worker-completion-and-lifecycle.md))
- **DI + Hosting.** Use `AddExecutionWorker<TSession>()` for plain DI, or `AddExecutionWorkerHostedService<TSession>()` to register both the worker and its hosted lifecycle.
- 💫 **Pluggable schedulers.** `LeastQueued` and `RoundRobin` ship in the box; bring your own via `IWorkerScheduler<TSession>`. ([ADR-0002](docs/adr/0002-pluggable-worker-scheduler.md))
- 🔭 **Batteries-included observability.** `ActivitySource` + `Meter` with public constant names, ready for OpenTelemetry. ([ADR-0003](docs/adr/0003-public-diagnostic-constants.md))
- 🪟 **First-class Windows STA.** Flip a boolean, get an STA worker thread on Windows; silently ignored elsewhere.
- ♻️ **Real session recycling.** After N operations, after a failure, or both — your call.
- 🛡️ **Terminal-once faulting.** When a worker goes bad, it says so *once*, loudly, via `WorkerFaulted` — no silent-dead-thread surprises.
- ⏱️ **Built-in execution deadlines & health checks.** Bound caller waits with `TimeSpan` extensions on `IExecutionDispatcher<TSession>` and wire readiness/degradation checks straight into `AddHealthChecks()`.
- ✏️ **Source Link + snupkg.** Step into the library from your debugger without guessing.

### 📦 Execution packages

| Package | What it gives you |
| --- | --- |
| [`AdaskoTheBeAsT.Interop.Execution`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution/) | ⚓ Core: `ExecutionWorker<TSession>`, `ExecutionWorkerPool<TSession>`, `IExecutionSessionFactory<TSession>`, `IContextualExecutionSessionFactory<TSession>`, `DelegateExecutionSessionFactory<TSession>`, `ExecutionAdmissionRejectedException`, deadline extensions, options, schedulers, diagnostics. |
| [`AdaskoTheBeAsT.Interop.Execution.DependencyInjection`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.DependencyInjection/) | 🧩 `Microsoft.Extensions.DependencyInjection` helpers: `AddExecutionWorker<TSession>()` / `AddExecutionWorkerPool<TSession>()` with automatic `IExecutionDispatcher<TSession>` forwarding, inline session delegates, worker-indexed resolvers, and `ValidateOnStart` `IOptions<T>` binding. |
| [`AdaskoTheBeAsT.Interop.Execution.Hosting`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.Hosting/) | 🏗️ `Microsoft.Extensions.Hosting` & `HealthChecks` integration: `IHostedService` wrappers and `IHealthCheck` registrations driving worker / pool lifetime and readiness from the generic host. |
| [`AdaskoTheBeAsT.Interop.Execution.AspNetCore`](https://www.nuget.org/packages/AdaskoTheBeAsT.Interop.Execution.AspNetCore/) | 🌐 ASP.NET Core Minimal API & `ProblemDetails` integration (`net11.0;net10.0`): `WithExecutionExceptionHandling`, `AddExecutionExceptionHandler`, AOT-safe source-generated diagnostics DTOs (`MapExecutionWorkerDiagnostics`, `MapExecutionWorkerPoolDiagnostics`), and `MapExecutionHealthProbes`. |

---

### 💡 The core idea

Instead of every interop-heavy engine reinventing:

- a queue 📑
- a worker thread 🧵
- startup synchronisation 🚀
- session lifetime ⏳
- disposal logic 🗑️
- failure / recycle behaviour ♻️

...you park that generic machinery in `ExecutionWorker<TSession>` or `ExecutionWorkerPool<TSession>`. Your engine becomes a thin adapter that answers three questions:

1. 🌱 How do I create a session?
2. 🥀 How do I dispose a session?
3. 🛠️ What work should run on that session?

That's it. The rest is the library's problem now.

```
                        ┌──────────────────────────────┐
   ExecuteAsync(x) ──▶  │   Channel<ExecutionWorkItem> │
                        │   (multi-writer, 1 reader)   │
                        └──────────────┬───────────────┘
                                       │
                                       ▼
                            ┌───────────────────────┐
                            │  Dedicated Thread     │
                            │  owns ONE TSession    │  ◀──  STA on Windows
                            │  runs work in FIFO    │        if you ask
                            └───────────┬───────────┘
                                        │
                                        ▼
                                ┌─────────────┐
                                │  TSession   │  (native libs, COM, ...)
                                └─────────────┘
```

---

### 🚀 Quick example

This complete console example uses top-level statements on modern .NET. The
session is a stub; replace `Render` and the factory cleanup with your native API.

```csharp
using System.Text;
using AdaskoTheBeAsT.Interop.Execution;

CancellationToken cancellationToken = CancellationToken.None;

// 1. Spin up the worker.
await using var worker = new ExecutionWorker<NativeSession>(
    new NativeSessionFactory(),
    new ExecutionWorkerOptions(
        name: "Native Render Worker",
        useStaThread: true,
        maxOperationsPerSession: 500));

await worker.InitializeAsync(cancellationToken);

// 2. Throw work at it. Returns when the work item completes.
byte[] bytes = await worker.ExecuteAsync(
    (session, ct) =>
    {
        ct.ThrowIfCancellationRequested();
        return session.Render("<h1>Hello</h1>");
    },
    new ExecutionRequestOptions(recycleSessionOnFailure: true),
    cancellationToken);

Console.WriteLine($"Produced {bytes.Length} bytes.");

public sealed class NativeSession
{
    public byte[] Render(string html) => Encoding.UTF8.GetBytes(html);
}

public sealed class NativeSessionFactory : IExecutionSessionFactory<NativeSession>
{
    public NativeSession CreateSession(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new NativeSession();
    }

    public void DisposeSession(NativeSession session)
    {
        // Free native handles here, on the owning worker thread.
    }
}
```

#### Pooled `ValueTask` hot path

Both the `IExecutionWorker<TSession>` and `IExecutionWorkerPool<TSession>`
interfaces and the concrete `ExecutionWorker<TSession>` and
`ExecutionWorkerPool<TSession>` types expose instance `ExecuteValueAsync`
overloads backed by pooled `IValueTaskSource<T>` work items on every supported
TFM. Use the same synchronous delegate as with `ExecuteAsync`; only the returned
completion type changes.

```csharp
byte[] bytes = await worker.ExecuteValueAsync(
    (session, ct) =>
    {
        ct.ThrowIfCancellationRequested();
        return session.Render("<h1>Hello</h1>");
    },
    cancellationToken: cancellationToken);
```

Await each returned ValueTask exactly once. If you need to share or repeatedly
await a result, use `ExecuteAsync`, or call `AsTask()` once and retain that Task.
Do not discard, double-await, or synchronously read an incomplete ValueTask.

Pooling avoids per-request source/Task allocations when an item can be reused;
startup, pool misses, delegates, channels, continuations, and tracing can still
allocate. The pooling API already existed in 1.0.0. The 2.0.0 improvement is safe
completion ownership and the same recovery behavior as the Task path.
See [ADR-0010](docs/adr/0010-worker-completion-and-lifecycle.md), which supersedes
the lifecycle design in [ADR-0007](docs/adr/0007-zero-alloc-value-task-source.md).

#### Execution deadlines (`TimeSpan timeout`)

`ExecutionDispatcherExtensions` provides `ExecuteAsync` and `ExecuteValueAsync`
extension overloads with a `TimeSpan timeout` on `IExecutionDispatcher<TSession>`:

```csharp
byte[] bytes = await worker.ExecuteAsync(
    (session, ct) =>
    {
        ct.ThrowIfCancellationRequested();
        return session.Render("<h1>Hello</h1>");
    },
    timeout: TimeSpan.FromSeconds(2),
    cancellationToken: cancellationToken);
```

The deadline bounds startup, queueing, and execution. Queued work that expires
before dequeue never runs; deadline expiry throws `TimeoutException`, while
caller cancellation throws `OperationCanceledException` with the caller's exact
`CancellationToken`. If a synchronous native call is already running when the
deadline fires, the caller returns promptly while the worker stays occupied
until the native call completes.

---

### 🏭 Pool: multiple workers

If one worker is not enough, use `ExecutionWorkerPool<TSession>`. Great fit when:

- 📁 you have several native library copies in separate folders
- 📦 each worker should load its own isolated DLL set
- ♻️ one failed worker session should recycle without touching the others
- 🏎️ you want several dedicated threads, but still serialised execution *per* worker

```csharp
await using var pool = new ExecutionWorkerPool<NativePoolSession>(
    workerIndex => new NativePoolSessionFactory($@"c:\native\slot-{workerIndex + 1:D2}"),
    new ExecutionWorkerPoolOptions(
        workerCount: 4,
        name: "Native Pool",
        useStaThread: true,
        maxOperationsPerSession: 250));

await pool.InitializeAsync(cancellationToken);

var result = await pool.ExecuteAsync(
    (session, ct) => session.Render("<h1>Hello from pool</h1>"),
    new ExecutionRequestOptions(recycleSessionOnFailure: true),
    cancellationToken);
```

> 💡 **Tip:** need every worker to share the exact same factory? There's a single-factory constructor overload too: `new ExecutionWorkerPool<T>(factory, options)`. Nice and tidy for stateless factories. ([ADR-0008](docs/adr/0008-uniform-snapshot-surface.md))

#### 🚦 Scheduling

The pool ships with two built-in schedulers and a public `IWorkerScheduler<TSession>` seam if you need something bespoke.

| Built-in | Icon | Semantics |
| --- | :-: | --- |
| `LeastQueuedWorkerScheduler<TSession>` *(default)* | ⚖️ | Picks the healthy worker with the smallest `QueueDepth`. Ties break via a shared rolling index so equal-depth workers rotate. Skips faulted workers. Early-exits when it finds a zero-depth worker. |
| `RoundRobinWorkerScheduler<TSession>` | 🔄 | Strict rotation across healthy workers via an `Interlocked` index. Skips faulted workers. |

Swap built-ins via options, or plug in a custom scheduler via the pool ctor:

```csharp
// Option A: pick a built-in via options.
var opts = new ExecutionWorkerPoolOptions(
    workerCount: 4,
    schedulingStrategy: SchedulingStrategy.RoundRobin);

// Option B: inject a custom scheduler.
IWorkerScheduler<NativeSession> custom = new MyAffinityScheduler();
await using var pool = new ExecutionWorkerPool<NativeSession>(
    workerIndex => new NativeSessionFactory(),
    new ExecutionWorkerPoolOptions(workerCount: 4),
    custom);
```

Rationale, trade-offs, and the faulted-worker contract are captured in [ADR-0002](docs/adr/0002-pluggable-worker-scheduler.md).

#### 🤔 When to use single worker vs. pool

- **Choose `ExecutionWorker<TSession>` when:**
  - 🔒 the native engine is effectively process-global
  - 🥵 the library is known to be thread-sensitive
  - ⛔ you want strict serialised access to one engine instance
  - 👑 you want exactly one owner thread
- **Choose `ExecutionWorkerPool<TSession>` when:**
  - 👤 you have isolated native copies per worker
  - 🏎️ the library can run in parallel across separate worker-owned sessions
  - 🚀 you want higher throughput
  - 🔧 you want one worker to recycle independently from the others

---

### 📚 Main types & options

#### ⚙️ `ExecutionWorker<TSession>`

A single dedicated background thread that owns one `TSession`. Submitted work runs sequentially in FIFO order. Implements `IDisposable` *and* `IAsyncDisposable`.

Owns 👇

- a multi-writer / single-reader `Channel` of work items
- one dedicated background `Thread` (optionally STA on Windows)
- startup / shutdown lifecycle (`InitializeAsync(CancellationToken)` + sync `Initialize`)
- configurable draining or cancellation of pending items on shutdown
- session reuse + session recycle after failure or after N operations
- observability via `Name`, `IsFaulted`, `Fault`, `QueueDepth`, `WorkerFaulted`, and the uniform `GetSnapshot()`

#### ⚙️⚙️⚙️⚙️ `ExecutionWorkerPool<TSession>`

Fan-out pool of `ExecutionWorker<TSession>` instances. Each pool worker owns a private session and a private queue; a pluggable `IWorkerScheduler<TSession>` picks which worker receives each submission.

Owns 👇

- multiple `ExecutionWorker<TSession>` instances
- pluggable work distribution (see [Scheduling](#-scheduling))
- one session per worker (ideal for isolated native DLL sets)
- separate worker-owned sessions (process-global native state still needs adapter-level isolation)
- parallel initialization and parallel disposal
- aggregate observability (`QueueDepth`, `IsAnyFaulted`, `WorkerFaults`, forwarded `WorkerFaulted`, and per-worker snapshots via `GetSnapshot().Workers`)

#### 🏭 `IExecutionSessionFactory<TSession>`, `IContextualExecutionSessionFactory<TSession>`, and `DelegateExecutionSessionFactory<TSession>`

```csharp
public interface IExecutionSessionFactory<TSession>
    where TSession : class
{
    TSession CreateSession(CancellationToken cancellationToken);
    void DisposeSession(TSession session);
}
```

Creates the thread-affine session (loading native libs, initialising modules) and disposes / unloads it. Both methods run on the dedicated worker thread.

Need the stable worker slot (`0..WorkerCount - 1`), pool size, session generation (`0, 1, 2, ...`), or previous recycle reason (`MaxOperationsReached` / `OperationFaulted`)? Implement `IContextualExecutionSessionFactory<TSession>` (or subclass `ContextualExecutionSessionFactory<TSession>`): `CreateSession` and `DisposeSession` receive the same `SessionLifecycleContext.SessionGeneration` for a given session lifetime.

Don't want to write a custom factory class just to invoke a constructor and `Dispose()`? Use `DelegateExecutionSessionFactory<TSession>` (or the inline delegate overloads in DI and Hosting):

```csharp
var factory = new DelegateExecutionSessionFactory<NativeSession>(
    (context, ct) => new NativeSession(context.WorkerIndex));
// Automatically checks ct.ThrowIfCancellationRequested() and calls (session as IDisposable)?.Dispose().
```

#### 🎛️ `ExecutionWorkerOptions`

`Name`, `UseStaThread`, `MaxStackSize` (`0` = runtime default, `> 0` = dedicated thread stack reservation in bytes), `MaxOperationsPerSession` (`0` = unlimited), `DisposeTimeout` (default `Timeout.InfiniteTimeSpan`), `Diagnostics` (scoped `ExecutionDiagnostics` instance — defaults to a process-wide `Shared` singleton), `BeforeThreadStart` (optional callback invoked synchronously on the caller before creating and starting the worker thread), `OnWorkerThreadStart` (invoked once on the dedicated worker thread after `ApartmentState` is set and before initial `CreateSession`), and `CreateWorkerThreadScope` (`Func<IDisposable?>?` invoked once on the dedicated worker thread before initial `CreateSession`, surviving session recyclings, and disposed on that exact worker thread strictly after the final `DisposeSession()`). Parameterless ctor + positional ctor + public setters + public `Validate()` so it binds cleanly via `IOptions<T>`.

`QueueCapacity` limits requests waiting for startup or execution (`0` = unlimited).
`ShutdownMode` selects `Drain` (default) or `CancelPending`. Options are validated
and copied when the worker is constructed; later mutations do not reconfigure it.

#### 🎛️ `ExecutionWorkerPoolOptions`

`WorkerCount`, `Name`, `UseStaThread`, `MaxStackSize`, `MaxOperationsPerSession`, `DisposeTimeout`, `SchedulingStrategy` (default `LeastQueued`), `Diagnostics`, `BeforeThreadStart` (invoked synchronously once per pool startup attempt before any worker thread is created), `OnWorkerThreadStart` (`Action<int>?` receiving `workerIndex`), and `CreateWorkerThreadScope` (`Func<int, IDisposable?>?` receiving `workerIndex`). Same binding and `Validate()` story.

`QueueCapacity` and `ShutdownMode` apply to each worker. Pool options are also
copied at construction. Capacity is per worker, not a shared pool-wide limit.

#### 🎛️ `ExecutionRequestOptions`

Per-call knob: `RecycleSessionOnFailure` (default `false`).

---

### ⚙️ Execution semantics

#### 🪟 STA behavior

If `UseStaThread: true` is set:

- ✅ On Windows, the worker thread is configured as `STA` via `SetApartmentState(ApartmentState.STA)` (guarded by `OperatingSystem.IsWindows()` on `net5+` and `PlatformID.Win32NT` on older TFMs).
- 🤷 On non-Windows, the flag is silently ignored.

That makes the option safe for cross-platform callers that want "STA when possible" behaviour.

The worker does **not** run a COM or UI message pump. STA alone is insufficient
for components that require one. Separate worker sessions also do not isolate
process-global native state; the adapter must supply any required process-wide
serialization or process isolation.

#### Startup, admission, cancellation, and shutdown

- Submit **synchronous** delegates only. An async lambda can escape the owning
  thread and outlive its session. Do not synchronously wait for nested work on
  the same worker.
- Async submissions return without waiting for initial session creation. Work
  is queued in FIFO order on each worker, including during startup.
- `InitializeAsync(token)` cancels only that caller's wait. Shared startup
  continues for other callers. Disposing the worker separately requests
  cancellation of initial session creation.
- A full `QueueCapacity` faults the submission with
  `ExecutionAdmissionRejectedException` (which derives from
  `InvalidOperationException` and exposes `WorkerName` and `QueueCapacity`);
  it does not block or silently drop work. The executing request is excluded
  from the limit. A pool does not retry another worker after capacity rejection.
- A request canceled before execution is skipped when dequeued. Once running,
  its delegate must observe its own token. Neither request cancellation nor
  shutdown forcibly interrupts managed or native code.
- `Drain` completes queued work on an available session. `CancelPending` skips
  requests not yet started. Both let running delegates finish before teardown.
  If initial creation is canceled or fails, queued requests cannot run and are
  completed with cancellation or failure.
- Every external `DisposeAsync()` joins the same actual teardown. A call from
  the owning worker only requests shutdown, avoiding a self-deadlock.
  Synchronous `Dispose()` can abandon its wait at `DisposeTimeout`; cleanup
  continues and a later `DisposeAsync()` still joins it.
- Hosted `StopAsync(token)` uses the host deadline to bound its wait, not the
  cleanup itself. If the token fires before teardown completes, awaiting
  `StopAsync` throws `OperationCanceledException`. Container disposal may still
  wait for a blocked native call.

Hard deadlines and recovery from a hung native call require a separate process.
See [ADR-0010](docs/adr/0010-worker-completion-and-lifecycle.md) for the ownership
and compatibility decisions.

#### ♻️ Session recycle story

You can choose to recycle the session:

- ❌ after a failed request — `ExecutionRequestOptions.RecycleSessionOnFailure = true`
- 💯 after a fixed number of operations — `ExecutionWorkerOptions.MaxOperationsPerSession > 0`
- ✨ or both

Set `maxOperationsPerSession: 0` when you want unlimited session lifetime and only failure-based recycling.

Task and ValueTask calls use the same failure and recycle policy. Completion
is published only after any required session teardown. A teardown error after
a successful delegate faults the request and worker. If the delegate also
failed, its exception remains the request failure and `Fault` records the
terminal teardown error. A canceled request does not count as a successful
operation or trigger failure-based recycling.

#### ⚠️ Faulting semantics

`ExecutionWorker<TSession>` is **terminal-once**: a session creation or teardown
failure latches `Fault` before `WorkerFaulted` is queued to the thread pool.
Subscribers run off the owning thread; throwing subscribers are contained.
Notification is asynchronous and may arrive after disposal completes. The first
terminal exception wins, and the worker cannot be re-initialised.

A delegate exception alone faults that request, optionally recycling its session.
An `OperationCanceledException` is cancellation only when the request token was
canceled; otherwise it is a failure for both Task and ValueTask calls. Future
submissions rethrow a terminal fault synchronously unless disposal has already
been requested, in which case they throw `ObjectDisposedException`.

Disposal joins teardown without rethrowing terminal session errors. Inspect
`Fault`, `IsFaulted`, or `WorkerFaulted` for those errors. Diagnostic-listener
exceptions do not fail requests; execution spans use the submitting activity
as their parent.

Pool consumers observe the same contract aggregated: `IsAnyFaulted`, `WorkerFaults`, and a forwarded `WorkerFaulted` event carrying the originating worker name. 🔔

---

### 🔌 Framework integrations

#### 🧩 DI integration

```csharp
using AdaskoTheBeAsT.Interop.Execution;
using AdaskoTheBeAsT.Interop.Execution.DependencyInjection;

// Option A: class-based session factory
services.AddSingleton<IExecutionSessionFactory<NativeSession>, NativeSessionFactory>();
services.AddExecutionWorker<NativeSession>(options =>
{
    options.Name = "Native Render Worker";
    options.UseStaThread = true;
    options.MaxOperationsPerSession = 500;
});

// Option B: inline session delegate + IServiceProvider-aware options (validated on start)
services.AddExecutionWorkerPool<NativeSession>(
    (sp, ctx, ct) => new NativeSession(ctx.WorkerIndex),
    (sp, options) =>
    {
        var cfg = sp.GetRequiredService<IOptions<HostPoolSettings>>().Value;
        options.WorkerCount = cfg.WorkerCount;
        options.QueueCapacity = cfg.QueueCapacity;
    });

// Resolve IExecutionDispatcher<NativeSession>, IExecutionWorker<NativeSession>,
// or IExecutionWorkerPool<NativeSession> from DI and use it as usual.
```

Both `AddExecutionWorker<TSession>` and `AddExecutionWorkerPool<TSession>` automatically forward `IExecutionDispatcher<TSession>` via `TryAddSingleton` and wire `IValidateOptions<T>` + `.ValidateOnStart()` so invalid option values fail fast at host startup. `AddExecutionWorkerPool<TSession>` resolves `IContextualExecutionSessionFactory<TSession>` when registered (falling back to `IExecutionSessionFactory<TSession>`), resolves an optional `IWorkerScheduler<TSession>`, and also offers worker-indexed (`(sp, workerIndex) => ...`) and inline-delegate (`(sp, ctx, ct) => ...`) overloads.

#### 🏗️ Generic host & health-check integration

```csharp
using AdaskoTheBeAsT.Interop.Execution.Hosting;

services.AddSingleton<IExecutionSessionFactory<NativeSession>, NativeSessionFactory>();
services.AddExecutionWorkerHostedService<NativeSession>(options =>
{
    options.Name = "Native Render Worker";
    options.UseStaThread = true;
});

services.AddHealthChecks()
    .AddExecutionWorkerHealthCheck<NativeSession>(
        configure: health => health.QueueDepthWarningThreshold = 16,
        tags: ["ready"]);
```

The registration includes the worker, `IExecutionDispatcher<TSession>` forwarding,
and its `IHostedService` wrapper; you do not need a separate
`AddExecutionWorker<TSession>()` call. Both DI and Hosting also support inline
`createSession` delegates (`DelegateExecutionSessionFactory<TSession>`) and
`Action<IServiceProvider, ...>` option callbacks with `.ValidateOnStart()`. The
wrapper drives `InitializeAsync` on `StartAsync` and joins `DisposeAsync` on
`StopAsync`.
In 2.0.0+, a canceled stop token cancels only that wait, not worker cleanup.
Repeated stops join the same teardown, subject to each caller's token.
`AddExecutionWorkerPoolHostedService<TSession>` and
`AddExecutionWorkerPoolHealthCheck<TSession>` cover the pool (reporting
`Unhealthy` before eager initialization completes, after disposal, or when all
workers fault, and `Degraded` on partial worker loss or elevated queue depth).

#### 🌐 ASP.NET Core Minimal API integration

```csharp
using AdaskoTheBeAsT.Interop.Execution.AspNetCore;
using AdaskoTheBeAsT.Interop.Execution.Hosting;

builder.Services.AddExecutionAspNetCoreJson();
builder.Services.AddExecutionWorkerPoolHostedService<NativeSession>(
    (sp, ctx, ct) => new NativeSession(ctx.WorkerIndex),
    (sp, options) =>
    {
        options.WorkerCount = 4;
        options.QueueCapacity = 32;
    });
builder.Services.AddHealthChecks()
    .AddExecutionWorkerPoolHealthCheck<NativeSession>(tags: ["ready"]);

var app = builder.Build();
app.MapExecutionHealthProbes(); // /healthz + /readyz
app.MapExecutionWorkerPoolDiagnostics<NativeSession>(); // AOT-safe /api/diagnostics

app.MapPost("/api/calculate", async (
        CalcRequest req,
        IExecutionDispatcher<NativeSession> dispatcher,
        CancellationToken ct) =>
    TypedResults.Ok(await dispatcher.ExecuteValueAsync(
        (session, token) => session.Calculate(req, token),
        TimeSpan.FromSeconds(5),
        ct)))
    .WithExecutionExceptionHandling("Native engine unavailable.");
```

`WithExecutionExceptionHandling` (available on both `RouteHandlerBuilder` and
`RouteGroupBuilder`, alongside the optional global
`builder.Services.AddExecutionExceptionHandler(...)` + `app.UseExceptionHandler()`
pipeline) maps:

- `ArgumentException` -> `400 Bad Request` `ProblemDetails` using
  `ExecutionAspNetCoreOptions.BadRequestTitle` (never echoing internal native
  paths or stack traces).
- `OperationCanceledException` when `HttpContext.RequestAborted` is canceled ->
  `499 Client Closed Request`.
- `TimeoutException`, `ExecutionAdmissionRejectedException`, or
  `ObjectDisposedException` -> `503 Service Unavailable` `ProblemDetails` using
  `ExecutionAspNetCoreOptions.UnavailableTitle` and an optional ceiling-rounded
  `Retry-After` header (`ExecutionAspNetCoreOptions.RetryAfter`).

`MapExecutionWorkerDiagnostics<TSession>` and
`MapExecutionWorkerPoolDiagnostics<TSession>` project snapshots through
source-generated DTOs (`ExecutionWorkerDiagnosticsDto` /
`ExecutionWorkerPoolDiagnosticsDto` backed by
`ExecutionAspNetCoreJsonSerializerContext`, exposing `faultType` instead of raw
`System.Exception`) so `/api/diagnostics` remains Native-AOT-safe and leak-free
even when workers fault. `MapExecutionHealthProbes` wires `/healthz` (zero-check
liveness) and `/readyz` (`"ready"`-tagged readiness) in a single call.

---

### 🔭 Observability

Every worker emits to an `ActivitySource` and `Meter` named `AdaskoTheBeAsT.Interop.Execution` (customisable per worker via `ExecutionWorkerOptions.Diagnostics` — see [ADR-0009](docs/adr/0009-scoped-execution-diagnostics.md) for scoped emitters).

| Instrument | Kind | Tags |
| --- | --- | --- |
| `ExecutionWorker.Execute` | 📑 `Activity` (span) | `worker.name` |
| `execution.worker.operations` | 📈 `Counter<long>` | `worker.name`, `outcome` ∈ `success` / `faulted` / `cancelled` |
| `execution.worker.session_recycles` | 📈 `Counter<long>` | `worker.name`, `reason` ∈ `max_operations` / `failure` |
| `execution.worker.queue_depth` | 📉 `ObservableGauge<int>` | `worker.name` |

All these identifiers are exposed as `public const string` on `ExecutionDiagnosticNames`, so telemetry pipelines can subscribe without hard-coding strings:

```csharp
using AdaskoTheBeAsT.Interop.Execution;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

builder.Services.AddOpenTelemetry()
    .WithTracing(t => t.AddSource(ExecutionDiagnosticNames.SourceName))
    .WithMetrics(m => m.AddMeter(ExecutionDiagnosticNames.SourceName));
```

When no activity listener is attached, `StartActivity` returns `null` and no
execution span is created. This does not guarantee allocation-free execution.

See [ADR-0003](docs/adr/0003-public-diagnostic-constants.md) for why the identifiers are a public contract.

---

## Unmanaged Family (`6.0.0`)

`AdaskoTheBeAsT.Interop.Unmanaged` (paired with the optional development-only Roslyn source generator `AdaskoTheBeAsT.Interop.Unmanaged.Generators`) replaces static `[DllImport]` / `[LibraryImport]` and hand-rolled `NativeLibrary` boilerplate with compile-time, instance-bound native bindings, RID path discovery, per-worker DLL isolation, zero-allocation callback pooling, and execution guards across `.NET Framework 4.7.2–4.8.1` and `.NET 10/11`.

### ⚡ Compile-time `[NativeApi]` bindings, path resolution & execution guards

Enable `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` when using `[NativeApi]` (on modern .NET the generator emits cached `delegate* unmanaged[...]` function pointers; on `.NET Framework` it emits cached `[UnmanagedFunctionPointer]` delegates from the same declaration):

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class EngineNativeApi
{
    [NativeExport("engine_init")]
    public partial int Init([NativeUtf8] string configPath);

    [NativeExport("engine_calculate", AlternateNames = ["ENGINE_CALCULATE"])]
    public partial int Calculate(double input, out double output);

    // Generates a `HasGetVersion` property and throws a descriptive EntryPointNotFoundException if called when absent.
    [NativeExport("engine_get_version", Optional = true)]
    public partial int GetVersion();
}

// 1. Resolve platform filename + RID-specific runtimes/<rid>/native path (with optional config override).
string libraryPath = NativeLibraryPathResolver.Resolve(
    "my_engine",
    new NativeLibraryPathResolutionOptions
    {
        ConfiguredPath = Environment.GetEnvironmentVariable("MY_ENGINE_PATH"),
    });

// 2. Load and bind atomically (automatically unloads the library if export binding throws).
//    For process-lifetime libraries that must never unload, wrap with ProcessPinnedLibrary<EngineNativeApi>.
using var library = new UnmanagedLibrary(libraryPath);
var api = new EngineNativeApi(library);

// 3. Guard x87/SSE floating-point control words and suppress Win32 error dialogs with zero allocations.
using (NativeExecutionGuard.EnterFrame())
{
    api.Init("/etc/my_engine.conf");
    api.Calculate(42.0, out double result);
    if (api.HasGetVersion)
    {
        int version = api.GetVersion();
    }
}
```

> **String marshaling scopes:** Annotate string parameters with `[NativeUtf8]`, `[NativeUtf16]`, or `[NativeAnsi]` (`CP_ACP`), or call `NativeUtf8Input`, `NativeAnsiScope`, `NativeByteString`, `ScopedBStr`, and `ScopedAnsiBStr` directly for stackalloc-with-pool-fallback zero-allocation marshaling.

### 🪝 Reverse-interop callbacks without per-call heap allocations

Pin managed delegates for the duration of native calls and reuse callback state across synchronous calls with `NativeCallbackStatePool<TState>` + `NativeCallbackExceptionBoundary` (never let managed exceptions cross a native stack frame):

```csharp
using var pin = UnmanagedLibrary.PinConcreteDelegate<ProgressCallback>(OnProgress);

using (var lease = NativeCallbackStatePool<CallbackState>.RentLease(static s => s.Reset()))
{
    lease.State.Target = collector;
    // Pass lease.State via NativeCallbackStateSlot<CallbackState> or a token from NativeCallbackTokenTable<CallbackState>,
    // invoke the native entry point with pin.Ptr, then rethrow any captured managed error after native returns:
    nativeRunWithProgress(pin.Ptr);
    lease.State.Exceptions.ThrowIfFaulted();
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate void ProgressCallback(int percent);
```

### 🧩 Per-worker DLL isolation, PE patching & `win-x86` `LargeAddressAware` (Windows)

When a legacy stateful native DLL (C/C++/Delphi/Fortran) stores mutable globals in `.data`/`.bss` or reads adjacent `.ini` files, stage an isolated copy per worker with `IsolatedLibrarySet` (which rewrites PE32/PE32+ import tables and stages companion files before `DllMain` runs):

```csharp
var options = new IsolatedLibrarySetOptions
{
    SourceDirectory = @"C:\Native\CalcEngine",
    IsolationRootDirectory = @"C:\Temp\IsolatedWorkers",
    WorkerIndex = workerIndex,
    NamespaceId = "PoolA",
    Generation = slotLease.Generation,
    Modules =
    [
        new IsolatedModuleSpecification("runtime", "DFORRT.dll")
        {
            AlwaysRenameWithWorkerSuffix = true,
            RewriteExportModuleName = true,
        },
        new IsolatedModuleSpecification("engine", "Engine.dll"),
    ],
};

using var workerSet = IsolatedLibrarySet.Create(options);
var api = new EngineNativeApi(workerSet["engine"]);
```

Need 4 GiB virtual address space on 64-bit Windows for a 32-bit `win-x86` host without running `editbin.exe`? Add `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` to your `.csproj`.

See [`docs/unmanaged/generators.md`](docs/unmanaged/generators.md) for the `[NativeApi]` / `[NativeExport]` source generator guide (real-world ABI lessons grouped by **C/C++**, **Delphi/Pascal**, **VB6/PowerBASIC**, **Fortran**, and **Rust C-ABI**, plus `ATI0001`–`ATI0019`), [`docs/unmanaged/type-mapping-samples.md`](docs/unmanaged/type-mapping-samples.md) for copy-paste samples covering **every string encoding/direction** (UTF-8, UTF-16, Windows ANSI `CP_ACP`, ASCII, Latin-1, Delphi `ShortString`, Fortran `CHARACTER*N`, `ScopedBStr`, `ScopedAnsiBStr`, `ComVariantBuffer`, `SafeArrayMarshal`) and **every raw ABI type**, and [`docs/unmanaged/README.md`](docs/unmanaged/README.md) for the complete Unmanaged guide (`PeImageEditor`, `LoadedModuleMemory` IAT redirection, `UnmanagedScratchBuffer`, and `NativeCallbackShutdownCoordinator`).

---

## Threading Family (`6.0.0`)

`AdaskoTheBeAsT.Interop.Threading` provides dedicated Windows STA schedulers, one-off STA execution, cooperative Win32 message pumping, thread-affinity and locale hygiene guards, cross-process named mutexes, and portable `Task`/`ValueTask` deadline timeouts.

### 🧵 Reusable STA scheduler & cooperative message pumping (Windows)

Reuse one `SingleThreadedApartmentTaskScheduler` per thread-affine COM component, and use `RunCooperativeAsync` + `StaYield` for long synchronous loops that must pump Windows messages and observe cancellation/timeouts:

```csharp
using System;
using System.Globalization;
using System.Threading;
using AdaskoTheBeAsT.Interop.Threading;

using var scheduler = new SingleThreadedApartmentTaskScheduler(
    new SingleThreadedApartmentTaskSchedulerOptions
    {
        ThreadName = "LegacyCom-STA",
        DefaultWorkItemTimeout = TimeSpan.FromSeconds(30),
        MaximumPendingWorkItems = 100,
        ThreadCulture = CultureInfo.InvariantCulture,
        WindowsThreadLocaleId = 0x0409, // en-US for VB6 / OLEAUT32 / Delphi decimal formatting
        ResetFloatingPointMaskAfterWorkItem = true,
    });

int total = await scheduler.RunCooperativeAsync(
    (staYield, ct) =>
    {
        int sum = 0;
        for (int i = 0; i < 10_000; i++)
        {
            ct.ThrowIfCancellationRequested();
            sum += i;
            staYield.Occasionally(); // Bounded Win32 message pump
        }

        return sum;
    },
    TimeSpan.FromSeconds(5),
    CancellationToken.None);

await scheduler.ShutdownAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
```

### 🧭 One-off STA execution, thread affinity & locale scopes

```csharp
// Isolated STA operation with timeout (or synchronous SingleThreadedApartmentTask.Run(...) inside a mutex)
var apartment = await SingleThreadedApartmentTask.RunWithTimeoutAsync(
    TimeSpan.FromSeconds(5),
    () => Thread.CurrentThread.GetApartmentState(),
    CancellationToken.None);

// Standalone guards on external STA worker threads (e.g. inside ExecutionWorkerPool<TSession>)
var affinity = ThreadAffinity.Capture();
affinity.ThrowIfWrongThread(ownerName: "CalculatorSession");

using var comLease = StaApartment.EnterScope(initializeOle: true);
using var locale = ThreadCultureScope.Enter(
    CultureInfo.InvariantCulture,
    CultureInfo.InvariantCulture,
    windowsThreadLocaleId: 0x0409);
```

### 🔒 Named cross-process mutexes & ⏳ portable task deadlines

```csharp
// Windows cross-process serialization with explicit session scope and abandonment failure
string data = MutexHelper.RunInMutex(
    "MyApp.SharedState",
    new MutexExecutionOptions { Timeout = TimeSpan.FromSeconds(2) },
    () => File.ReadAllText("shared-state.json"),
    CancellationToken.None);

// Portable (Windows / Linux / macOS) cooperative linked-deadline timeout on Task and ValueTask
int computed = await TaskExtension.TimeoutAfterAsync(
    async linkedToken =>
    {
        await Task.Delay(100, linkedToken);
        return 42;
    },
    TimeSpan.FromSeconds(2),
    CancellationToken.None);
```

> **Two rules:** Pass **synchronous delegates only** to STA and mutex APIs (async lambdas break STA/mutex affinity across awaits), and remember that timeouts bound the caller's wait rather than forcibly terminating blocked native code.

See [`docs/threading/README.md`](docs/threading/README.md) for all scheduler options, DI registration, diagnostics, and COM integration patterns.

---

## COM Family (`6.0.0`)

`AdaskoTheBeAsT.Interop.COM` runs registration-free COM servers from a DLL + `.manifest` without `regsvr32` or global registry state, supports isolated multi-coclass worker scopes and lazy STA reuse, and automatically falls back on headless **Windows Nano Server 2025** containers where Side-by-Side (`sxs.dll`) and `win32u.dll` are absent.

### 🏢 Registration-free COM activation (no `regsvr32`)

```csharp
using System;
using System.IO;
using AdaskoTheBeAsT.Interop.COM;

IComExecutor executor = new ComExecutor(); // Thread-safe; register as singleton in DI
string dll = Path.Combine(AppContext.BaseDirectory, "NativeCOM.dll");
string manifest = Path.Combine(AppContext.BaseDirectory, "NativeCOM.manifest");

var creation = executor.Create(dll, manifest, () => new NativeCOM.StringConcatenatorClass());
if (!creation.Success)
{
    throw new InvalidOperationException("COM activation failed.", creation.Exception);
}

using var handle = creation.Value!;
Console.WriteLine(handle.ComObject!.ConcatStrings("Hello, ", "COM!"));
```

### 🔄 Multi-coclass worker scopes, manifest rewriting & `ScopedComInstance<T>`

For stateful COM servers running inside parallel STA worker pools (such as `ExecutionWorkerPool<TSession>`):

```csharp
// 1. Rewrite staged worker manifest safely (renames DLL, strips licensee PII, idempotent atomic write)
ComManifestRewriter
    .FromFile(templateManifestPath)
    .WithAssemblyIdentityName("SampleEngine.Worker00")
    .RenameFile("SampleEngine.dll", "SampleEngine_00.dll")
    .StripDescriptions()
    .SaveIfChanged(workerManifestPath);

// 2. Activate a persistent scope, instantiate via DllGetClassObject, and unload cleanly on recycle
var options = new ComActivationOptions
{
    ForceInProcessFallback = true,
    PreloadModules = true,
    UnloadModulesOnDeactivate = true,
    PumpPendingMessages = false,
};

// 3. Optionally wrap activation + coclass creation in ScopedComInstance<T> on the owning STA thread
//    (reuse: true retains one instance across calls; reuse: false creates/disposes per Acquire() lease).
using var owner = new ScopedComInstance<ISampleEngine>(
    reuse: true,
    activate: () =>
    {
        var act = executor.Activate(workerDllPath, workerManifestPath, options);
        return act.Success ? act.Value! : throw act.Exception!;
    },
    create: scope =>
    {
        var created = scope.CreateInstance<ISampleEngine>(typeof(SampleEngineClass).GUID);
        return created.Success ? created.Value! : throw created.Exception!;
    });

using (var lease = owner.Acquire())
{
    using (ComAutomationLocaleScope.Enter())
    {
        int hr = lease.Instance.ComputeRate("1234.56", out double rate);
        if (hr < 0)
        {
            throw ComErrorDiagnostics.CreateExceptionForHr(hr); // Reads IErrorInfo + VB6 error codes
        }
    }
}
```

### 🐳 Windows Nano Server 2025 cooperation (all 4 families)

On Windows Nano Server 2025 (`mcr.microsoft.com/windows/nanoserver:ltsc2025`), `CreateActCtxW` fails (`ERROR_INVALID_FUNCTION`) because `sxs.dll` is omitted, unshimmed `CoInitializeEx(STA)` fails (`E_NOTIMPL`) because `win32u.dll` is omitted, and legacy forwarder stubs (`kernel32.dll`, `user32.dll`, `advapi32.dll`, `ole32.dll`) live in `System32\forwarders` (`SysWOW64\forwarders` on x86).

The four package families cooperate cleanly without cross-package dependencies:

- **COM (`AdaskoTheBeAsT.Interop.COM`):** Automatically detects Nano Server (`NanoServerOptions.IsNanoServerHost`), adds `forwarders` to `PATH`, switches `.manifest` activation to `DllGetClassObject` + apartment-scoped `CoRegisterClassObject`, and coordinates with the OS-level `nanoserver_sta_shim.dll` on [`adaskothebeast/nanoserver`](https://hub.docker.com/r/adaskothebeast/nanoserver) images (or activates its built-in strict-W^X in-process STA/window/OLE2/`CLSID_DispenserManager` shims on stock Microsoft Nano Server images). Call `NanoServerOptions.PrepareProcess(...)` once at startup and `ComStaRuntimeLease.Activate(...)` per worker session.
- **Execution + Threading (`Execution.Hosting` + `Threading`):** Compose `ExecutionPoolConfiguration.ConfigureStaPool` with `ExecutionStaPoolOptions` (`BeforeThreadStart = NanoServerOptions.PrepareProcess`, `OnWorkerThreadStart = StaWorkerHooks.VerifyNativeStaOnWindows`, `CreateWorkerThreadScope = StaWorkerHooks.EnterOleStaScopeOnWindows`) and `LeasedExecutionSessionFactory<TSession, WorkerSlotLease>`.
- **Unmanaged (`Unmanaged` + `Unmanaged.Generators`):** Isolate stateful native DLL graphs per worker via `IsolatedLibrarySet` (`RequireAsciiWorkerPaths = true`, `MaxWorkerFilePathLength = 240`), bind exports cleanly with `[NativeApi]`, guard FPU/error-mode state with `NativeExecutionGuard.EnterFrame()`, and enable `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` on `win-x86` containers for 4 GiB virtual address space.

See the dedicated [Windows Nano Server 2025 Cooperation Guide](docs/nanoserver.md) for the complete end-to-end sample, `NanoServerOptions` / `NanoServerDataAccessCompatibility` reference, Dockerfile checklist, and troubleshooting matrix, plus [`docs/com/README.md`](docs/com/README.md) for `ComClassFactory`, `ComModuleDiagnostics`, `SafeArrayMarshal`, `ComVariantBuffer`, and `ComModuleQuirks`.

---

## 🧪 Repository layout, build, and test

### Solutions & layout

- **`AdaskoTheBeAsT.Interop.slnx`** — Full Windows managed solution (all 8 `src/` packages + all 9 `test/` projects, including Windows COM, Roslyn generator tests, and native CMake/MSVC fixtures).
- **`AdaskoTheBeAsT.Interop.Portable.slnx`** — Cross-platform managed solution for Linux/macOS (all 8 `src/` packages + 8 portable test projects, excluding Windows-only `COM.Test`).
- **`native/NativeCOM/NativeCOM.slnx`** — Standalone Visual C++ ATL solution for the `NativeCOM` Windows test fixture.
- **`samples/`** — `MutexProbe`, `StaService`, and `NativeSmoke` (including Trimmed and NativeAOT smoke modes).
- **`benchmarks/`** — `Threading.Benchmarks` and `CallbackBenchmarks`.
- **`scripts/`** — Validation, CI, and release allowlist scripts under `scripts/ci/`, `scripts/threading/`, and `scripts/unmanaged/`.

### Build and test

```powershell
# Windows (all 8 packages + 9 test suites, requires CMake and VS C++ tools for native fixtures)
dotnet build .\AdaskoTheBeAsT.Interop.slnx
dotnet test --solution .\AdaskoTheBeAsT.Interop.slnx --no-build

# Linux / cross-platform portable solution (all 8 packages + 8 portable test suites)
dotnet build .\AdaskoTheBeAsT.Interop.Portable.slnx
dotnet test --solution .\AdaskoTheBeAsT.Interop.Portable.slnx --no-build
```

| Project | Role |
| --- | --- |
| `test/unit/AdaskoTheBeAsT.Interop.Execution.Test` | 🔬 Unit + behavioural (fault propagation, dispose idempotency, cancellation, deadlines, contextual & delegate factories, `ExecutionAdmissionRejectedException`, `BeforeThreadStart`, `MaxStackSize`, `OnWorkerThreadStart`, `CreateWorkerThreadScope`, telemetry smoke, scheduler contract). |
| `test/unit/AdaskoTheBeAsT.Interop.Execution.DependencyInjection.Test` | 🧩 DI registration, `IExecutionDispatcher<TSession>` forwarding, `IServiceProvider` options + `ValidateOnStart`, contextual/indexed/delegate factory resolution. |
| `test/unit/AdaskoTheBeAsT.Interop.Execution.Hosting.Test` | 🏗️ `IHostedService` start/stop lifecycle, idempotent registration/shutdown, startup option validation, worker/pool `IHealthCheck` transitions. |
| `test/unit/AdaskoTheBeAsT.Interop.Execution.AspNetCore.Test` | 🌐 Minimal API `TestServer` filter/exception-handler status mappings (`200`/`400`/`499`/`503`), strict source-generated `/api/diagnostics` under faults, and `/healthz` + `/readyz` probes (`net11.0;net10.0`). |
| `test/integ/AdaskoTheBeAsT.Interop.Execution.IntegrationTest` | 🤝 Multi-threaded submission, STA on Windows, reentrant dispose, multi-pool contextual session recycling, zero-alloc `ValueTask`, snapshot surface, scoped diagnostics. |
| `test/unit/AdaskoTheBeAsT.Interop.Threading.Test` | 🧵 Windows STA scheduler, named mutexes, cooperative timeouts, culture/locale hygiene, FPU hygiene (portable subset runs on Linux). |
| `test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test` | ⚙️ Cross-platform CMake native fixtures (`test/native/unmanaged/`), loader/export lookup, delegate pinning, PE image editing, IAT patching, isolated library sets, execution guards, M3 native memory/callback lifecycle probes, and M4 generated `[NativeApi]` runtime tests. |
| `test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test` | 🧩 Roslyn incremental source generator caching, deterministic output, `.NET Framework` fallback, and `ATI0001`–`ATI0005`, `ATI0012`, `ATI0015`–`ATI0019` diagnostic tests (`net11.0;net10.0`). |
| `test/unit/AdaskoTheBeAsT.Interop.COM.Test` | 🏢 Windows x86/x64 registration-free COM activation contexts, `NativeLifetimeProbe`, Nano Server fallback/W^X shims, manifest rewriter, and scoped COM ownership. |

All multi-targeted library and test projects target `net11.0`, `net10.0`, `net481`, `net48`, and `net472`, while `Execution.AspNetCore` and `Execution.AspNetCore.Test` target `net11.0` and `net10.0`.

---

## 🔁 Migrating

- **Execution (`2.x -> 3.0.0`):** see the [3.0.0 migration guide](docs/migration-3.0.0.md). Retarget any `net8.0` or `net9.0` projects to `net10.0` or `net11.0`; on `net11.0`, `net10.0`, `net481`, `net48`, and `net472`, existing `2.2.0` APIs remain source- and binary-compatible.
- **Execution (`1.0.x -> 2.0.0`):** see the [2.0.0 migration guide](docs/migration-2.0.0.md). Covers retargeting from `.NET Framework < 4.7.2`, before/after completion and fault ordering, option snapshots, `QueueCapacity`, and `ShutdownMode`.
- **Companion families:** [`docs/threading/MIGRATION.md`](docs/threading/MIGRATION.md), [`docs/unmanaged/MIGRATION.md`](docs/unmanaged/MIGRATION.md), and [`docs/com/MIGRATION.md`](docs/com/MIGRATION.md).

---

## 📜 Architecture Decision Records

Small, self-contained design decisions taken on this codebase live under [`docs/adr/`](docs/adr/README.md) (and [`docs/com/adr/`](docs/com/adr/README.md) for COM). Execution highlights:

- 🧭 [ADR-0002 — pluggable worker scheduler](docs/adr/0002-pluggable-worker-scheduler.md)
- 🏷️ [ADR-0003 — public diagnostic constants](docs/adr/0003-public-diagnostic-constants.md)
- ⚡ [ADR-0007 — zero-allocation `ExecuteValueAsync`](docs/adr/0007-zero-alloc-value-task-source.md)
- 📸 [ADR-0008 — uniform snapshot surface](docs/adr/0008-uniform-snapshot-surface.md)
- 🔭 [ADR-0009 — scoped `ExecutionDiagnostics`](docs/adr/0009-scoped-execution-diagnostics.md)
- [ADR-0010 — 2.0.0 completion ownership and lifecycle](docs/adr/0010-worker-completion-and-lifecycle.md)
- 🎯 [ADR-0011 — .NET 11 target framework matrix and 3.0.0 baseline](docs/adr/0011-net11-target-framework-matrix.md)
- 🪪 [ADR-0012 — contextual session lifecycle and indexed DI/Hosting](docs/adr/0012-contextual-session-lifecycle.md)
- 🚦 [ADR-0013 — `BeforeThreadStart` startup ordering hook](docs/adr/0013-before-thread-start-hook.md)
- ⏱️ [ADR-0014 — execution deadline extension overloads](docs/adr/0014-execution-deadline-extensions.md)
- 🩺 [ADR-0015 — Hosting `IHealthCheck` and readiness snapshots](docs/adr/0015-hosting-health-checks-and-readiness-snapshots.md)
- 🚫 [ADR-0016 — typed `ExecutionAdmissionRejectedException`](docs/adr/0016-typed-admission-rejected-exception.md)
- 🔌 [ADR-0017 — `IExecutionDispatcher` forwarding and validated DI options](docs/adr/0017-dispatcher-forwarding-and-validated-di-options.md)
- 🧩 [ADR-0018 — `DelegateExecutionSessionFactory` and inline delegates](docs/adr/0018-delegate-execution-session-factory.md)
- 🌐 [ADR-0019 — `Execution.AspNetCore` and AOT-safe diagnostics](docs/adr/0019-aspnetcore-execution-integration-and-safe-diagnostics.md)
- 🧵 [ADR-0020 — worker `MaxStackSize` and thread-affine scopes](docs/adr/0020-worker-thread-stack-size-and-thread-affine-scopes.md)

---

## 🤖 AI Coding Assistant Skills

Reusable Agent Skills (`SKILL.md` format compatible with **Factory Droid**, **Claude Code**, **OpenAI Codex**, **GitHub Copilot**, and **Cursor**) live under [`.agents/skills/`](.agents/skills/README.md):

| Skill | Focus |
| --- | --- |
| [`interop-native-api-migration`](.agents/skills/interop-native-api-migration/SKILL.md) | Migrating `[DllImport]` / `[LibraryImport]` / delegates to `[NativeApi]` / `[NativeExport]`, mapping every string encoding and every native type (C/C++, Delphi, VB6/PowerBASIC, Fortran, Rust), zero-alloc callbacks, and fixing `ATI0001`–`ATI0019`. |
| [`interop-nanoserver-com-sta`](.agents/skills/interop-nanoserver-com-sta/SKILL.md) | Hosting registration-free COM, dedicated STA worker pools, and isolated native DLLs on Windows Nano Server 2025 (`ltsc2025`) and `adaskothebeast/nanoserver` (x64 & x86), plus shim configuration and troubleshooting. |
| [`interop-worker-isolation-and-pools`](.agents/skills/interop-worker-isolation-and-pools/SKILL.md) | Scaling stateful native/COM DLLs across parallel workers with `IsolatedLibrarySet`, `WorkerSlotAllocator`, `PeImageEditor`, `ExecutionWorkerPool<TSession>`, `LeasedExecutionSessionFactory`, `VersionedResourceProvider`, `ExecutionBudgetGate`, and `win-x86` `LargeAddressAware`. |

See [`.agents/skills/README.md`](.agents/skills/README.md) for one-line install and copy instructions per AI tool.

---

## 📚 Further reading

- 📝 [`CHANGELOG.md`](./CHANGELOG.md) — full release history across consolidated releases.
- 🐳 [`docs/nanoserver.md`](docs/nanoserver.md) — cross-family Windows Nano Server 2025 cooperation guide (`COM` + `Threading` + `Execution` + `Unmanaged`).
- 🧩 [`docs/unmanaged/generators.md`](docs/unmanaged/generators.md) — `[NativeApi]` / `[NativeExport]` source generator guide, technology-grouped ABI lessons (C/C++, Delphi/Pascal, VB6/PowerBASIC, Fortran, Rust), and `ATI0001`–`ATI0019` diagnostic cheat sheet.
- 🔤 [`docs/unmanaged/type-mapping-samples.md`](docs/unmanaged/type-mapping-samples.md) — complete copy-paste cookbook for every string encoding/direction and every native type category.
- 🤖 [`.agents/skills/README.md`](.agents/skills/README.md) — reusable AI coding assistant skills for native ABI migration, Nano Server COM/STA, and worker isolation.
- 📄 [`wkhtml.md`](./wkhtml.md) — WkHtml migration notes.
- 📁 [`docs/adr/`](docs/adr/README.md) — design rationale for architectural decisions.

---

## 🙋 Contributing

Found a bug? Got an idea? Spotted a typo that's been haunting you? 👻

1. 🐙 Open an issue describing the problem or the proposal.
2. 🛠️ Fork + branch (`feature/your-idea`).
3. ✅ Run `dotnet build` + `dotnet test` across the full matrix.
4. ✨ Add/update tests and an ADR if the change is load-bearing.
5. 🚀 Open a PR — the strict-build + CI will do the rest.

---

<p align="center">
  Built for the kind of interop code that likes <strong>one owner thread</strong>, <strong>explicit lifecycle</strong>, and <strong>zero drama</strong>. ✨<br/>
  Made with ❤️ (and a lot of coffee ☕) by <a href="https://github.com/AdaskoTheBeAsT">AdaskoTheBeAsT</a>.
</p>
