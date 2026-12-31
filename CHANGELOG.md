# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [6.0.0]

Consolidates `AdaskoTheBeAsT.Interop.Execution`, `AdaskoTheBeAsT.Interop.Threading`,
`AdaskoTheBeAsT.Interop.Unmanaged`, and `AdaskoTheBeAsT.Interop.COM` into a single
repository and introduces `AdaskoTheBeAsT.Interop.Unmanaged.Generators` (eight NuGet
packages in total) published under unified `6.0.0` releases while preserving each
existing package's ID, assembly name, public namespace, and target framework matrix
(`net11.0`, `net10.0`, `net481`, `net48`, `net472`; `Execution.AspNetCore` targets
`net11.0;net10.0`; `Unmanaged.Generators` ships as a `netstandard2.0` C# analyzer
package under `analyzers/dotnet/cs/`).

### Added in 6.0.0 (`Execution`)

- **Versioned hot-swappable resource snapshots (`AdaskoTheBeAsT.Interop.Execution`):**
  `IVersionedResourceProvider<T>`, `VersionedResourceProvider<T>`,
  `VersionedResourceLease<T>`, and `VersionedResourceChangedEventArgs` providing
  thread-safe reference-counted snapshots with lazy/eager factories, manual
  `CreateManual` providers, lock-free steady-state `TryAcquireIfChanged`,
  `Reload` / `ReloadAndAcquire` / `Swap` / `SwapAndAcquire`, `ResourceChanged`
  notifications, custom release actions, and deterministic disposal once the
  last lease completes.
- **Reentrancy guards, explicit `ShutdownAsync`, budget gates, and pipeline coordination (`AdaskoTheBeAsT.Interop.Execution` & `Execution.Hosting`):**
  `IExecutionReentrancyGuard` and opt-in `RejectReentrantCalls` on
  `ExecutionWorkerOptions`, `ExecutionWorkerPoolOptions`, and
  `ExecutionStaPoolOptions`; idempotent `IExecutionDispatcher<TSession>.ShutdownAsync(ExecutionShutdownMode?, CancellationToken)`
  and explicit shutdown-mode constructors on `ExecutionWorkerHostedService<TSession>`
  and `ExecutionWorkerPoolHostedService<TSession>`; overflow-safe
  `ExecutionBudgetGate` / `ExecutionBudgetLease` / `ExecutionBudgetSnapshot` for
  concurrency-slot and aggregate/per-reservation byte budgets; and
  `ExecutionPipelineCoordinator` / `ExecutionPipelineLease` for whole-pipeline
  admission, cooperative `CancelPending` signalling, and drained teardown
  ([ADR 0023](docs/adr/0023-reentrancy-guards-explicit-shutdown-budgets-and-pipeline-coordination.md)).

### Added in 6.0.0 (`Unmanaged` & `Unmanaged.Generators`)

- **Cross-platform native path resolution & atomic load-and-bind (`AdaskoTheBeAsT.Interop.Unmanaged`):**
  `NativeLibraryPathResolver` and `NativeLibraryPathResolutionOptions` for
  configured path/directory overrides, `runtimes/<rid>/native` probing with Linux
  musl detection and glibc fallback, extra probe directories, and deterministic
  deduplicated candidate lists, plus `UnmanagedLibrary.LoadAndBind<TBinding>` for
  exception-safe library loading and export binding.
- **Zero-allocation execution guard frame (`AdaskoTheBeAsT.Interop.Unmanaged`):**
  `NativeExecutionFrame` (`ref struct`) and `NativeExecutionGuard.EnterFrame(...)`
  for stack-bound, zero-allocation floating-point and thread-error-mode hygiene
  (with `default` acting as a no-op frame for conditional guarding).
- **Shared native memory contracts (`AdaskoTheBeAsT.Interop.Unmanaged`):**
  `NativeUtf8View` (`readonly ref struct` distinguishing null vs non-null empty on
  equality while `SequenceEqual` compares byte content), `NativeUtf8Input` /
  `NativeUtf8Scope` (NUL-terminated UTF-8 marshaling and `ValidateNoEmbeddedNull`),
  `NativeMemoryValidation`, `DependentSafeHandle` (child-before-parent safe
  release ordering), and hardened `UnmanagedScratchBuffer` pointer leases with
  `AllocateCopy` helpers ([ADR 0011](docs/unmanaged/adr/0011-shared-native-memory-and-callback-lifecycle-contracts.md)).
- **Callback lifecycle contracts (`AdaskoTheBeAsT.Interop.Unmanaged`):**
  `NativeCallbackExceptionBoundary`, thread-scoped reentrant
  `NativeCallbackStateSlot<TState>` / `NativeCallbackStateScope<TState>`,
  zero-allocation `NativeCallbackStatePool<TState>` / `NativeCallbackStatePoolLease<TState>`,
  generation-guarded `NativeCallbackToken` / `NativeCallbackTokenTable<TState>` /
  `NativeCallbackLease<TState>`, and `NativeCallbackShutdownCoordinator`
  ([ADR 0011](docs/unmanaged/adr/0011-shared-native-memory-and-callback-lifecycle-contracts.md)).
- **Instance-bound native API source generator (`AdaskoTheBeAsT.Interop.Unmanaged` + `AdaskoTheBeAsT.Interop.Unmanaged.Generators`):**
  public `[NativeApi]` and `[NativeExport]` attributes plus a standalone
  development-only Roslyn `IIncrementalGenerator` emitting cached
  `delegate* unmanaged[Cdecl|Stdcall]` fields on modern .NET and concrete
  `[UnmanagedFunctionPointer]` delegates on `.NET Framework`, optional `Has<Method>`
  capability checks, non-colliding constructors (`InitializeNativeExports`), and
  raw-ABI compile-time diagnostics `ATI0001`–`ATI0005`, `ATI0012`, `ATI0015`–`ATI0019`
  ([ADR 0012](docs/unmanaged/adr/0012-instance-bound-native-api-source-generator.md)),
  extended with blittable `ref`/`out`/`in`/`ref readonly` parameters,
  `CLong` / `CULong` support, `SetLastError` on `[NativeApi]` / `[NativeExport]`,
  parameterless `[NativeExport]` method-name defaults with `AlternateNames`
  fallback chains, and opt-in `[NativeUtf8]`, `[NativeUtf16]`, and `[NativeAnsi]`
  string parameter marshaling
  ([ADR 0015](docs/unmanaged/adr/0015-runtime-ownership-cleanup-pinned-libraries-and-extended-native-api-generation.md)).
- **Process-wide native runtime ownership, rollback cleanup, pinned libraries, and scoped string/BSTR helpers (`AdaskoTheBeAsT.Interop.Unmanaged`):**
  `NativeRuntimeOwnership` / `NativeRuntimeOwnershipLease`, `NativeCleanup`,
  `ProcessPinnedLibrary` / `ProcessPinnedLibrary<TBinding>`, pinned library reuse in
  `IsolatedLibrarySet`, 2-string `NativeUtf8Input.InvokeWithNullTerminated` +
  `WriteNullTerminated(string, byte*, int)`, `CP_ACP` ANSI (`NativeAnsiScope` and
  `NativeByteString` ANSI helpers), `NativeByteString.ReadNullTerminatedUtf16`,
  scoped ASCII / Latin-1 / pinned UTF-16 helpers, `ScopedBStr`, and
  `ScopedAnsiBStr` ([ADR 0015](docs/unmanaged/adr/0015-runtime-ownership-cleanup-pinned-libraries-and-extended-native-api-generation.md)).

### Consolidated Package Baselines

- **Execution (from `3.1.0`):** Includes `ExecutionPoolConfiguration` (`IsValid` and
  `ConfigureStaPool`; see [ADR 0021](docs/adr/0021-hosted-pool-configuration.md)) and
  all `3.0.0` `.NET 11` execution, hosting, and ASP.NET Core features documented below.
- **Threading (from `5.0.0`):** Includes `.NET 11` retargeting, default native COM STA
  verification, synchronous `SingleThreadedApartmentTask.Run`, `ThreadAffinity`,
  `StaApartment` / `StaApartmentScope`, culture and `SetThreadLocale` hygiene,
  `CreateThreadScope`, `MaxStackSize`, opt-in post-work message pumping and x86 FPU
  hygiene, and cooperative `ValueTask` deadline timeouts. See
  [`docs/threading/CHANGELOG.md`](docs/threading/CHANGELOG.md).
- **Unmanaged (from `5.1.0` + `6.0.0` additions above):** Includes `5.0.0` `.NET 11`,
  isolation, and PE-editing features plus `5.1.0` per-slot `WorkerSlotLease.Generation`
  and `UnmanagedLibrary.GetRequiredUnmanagedFunction<TDelegate>`
  ([ADR 0010](docs/unmanaged/adr/0010-worker-generations-and-required-delegates.md)).
  See [`docs/unmanaged/CHANGELOG.md`](docs/unmanaged/CHANGELOG.md).
- **COM (from `5.1.0`):** Includes `5.0.0` `.NET 11`, activation scopes, and Nano
  Server shims plus `5.1.0` thread-affine `ScopedComInstance<T>` instance leases
  ([ADR 0039](docs/com/adr/0039-scoped-com-instances.md)) and opt-in x86 Nano Server
  `NanoServerDataAccessCompatibility` setup for private legacy data access components
  ([ADR 0040](docs/com/adr/0040-nano-server-data-access-compatibility.md)). See
  [`docs/com/CHANGELOG.md`](docs/com/CHANGELOG.md).

## [3.1.0]

Adds a shared hosted STA pool configuration and validation helper without changing existing worker defaults.

### Added

- `ExecutionPoolConfiguration.IsValid` for options validation and `ConfigureStaPool`
  for hosted STA pool callbacks, letting callers supply their own worker limit
  while keeping custom stack sizing, startup hooks, and deadline application in
  their integration ([ADR 0021](docs/adr/0021-hosted-pool-configuration.md)).

## [3.0.0]

Upgrades the solution to .NET 11 (`11.0.100`) and C# 14, updates the supported
target framework matrix to `net11.0`, `net10.0`, `net481`, `net48`, and
`net472`, introduces the companion `AdaskoTheBeAsT.Interop.Execution.AspNetCore`
package (`net11.0;net10.0`), and adds contextual session lifecycle metadata,
delegate session factories, worker-indexed and `IServiceProvider`-aware DI /
Hosting registration with `IExecutionDispatcher<TSession>` forwarding and
`ValidateOnStart`, typed admission-rejection exceptions, dedicated worker-thread
stack sizing and thread-affine lifecycle scopes, execution deadline extensions,
and Hosting `IHealthCheck` support.

**Breaking change:** `.NET 8` (`net8.0`) and `.NET 9` (`net9.0`) support has
been removed, `.NET 11` (`net11.0`) has been added, and package dependency
floors move to `11.0.0` (on `net11.0` and `.NET Framework`) and `10.0.15` (on
`net10.0`). On retained targets, existing `2.2.0` public signatures remain
source- and binary-compatible. See the
[2.x to 3.0.0 migration guide](docs/migration-3.0.0.md) for upgrade steps.

### Removed

- **`.NET 8` (`net8.0`) and `.NET 9` (`net9.0`) target frameworks** from the
  three multi-targeted packages and four multi-targeted test projects. The
  supported five-target matrix is `net11.0`, `net10.0`, `net481`, `net48`, and
  `net472` (`AdaskoTheBeAsT.Interop.Execution.AspNetCore` targets `net11.0` and
  `net10.0`).

### Added

- **Contextual session lifecycle (`EX-01`):**
  `SessionLifecycleContext`, `SessionRecycleReason` (`MaxOperationsReached`,
  `OperationFaulted`), `IContextualExecutionSessionFactory<TSession>` (deriving
  from `IExecutionSessionFactory<TSession>`), and the abstract
  `ContextualExecutionSessionFactory<TSession>` base class. Contextual factories
  receive a stable `WorkerIndex` (`0` for standalone workers, `0..WorkerCount-1`
  in pools), `WorkerCount`, `WorkerName`, `ManagedThreadId`,
  `PreviousRecycleReason`, and the same `SessionGeneration` across matching
  `CreateSession` and `DisposeSession` calls, incrementing `SessionGeneration`
  only after a session or replacement is successfully created.
- **Worker-indexed DI and Hosting overloads (`EX-01`):**
  `AddExecutionWorkerPool<TSession>(Func<IServiceProvider, int, IExecutionSessionFactory<TSession>>, ...)`
  in `AdaskoTheBeAsT.Interop.Execution.DependencyInjection` and
  `AddExecutionWorkerPoolHostedService<TSession>(Func<IServiceProvider, int, IExecutionSessionFactory<TSession>>, ...)`
  in `AdaskoTheBeAsT.Interop.Execution.Hosting`, plus automatic resolution of
  `IContextualExecutionSessionFactory<TSession>` ahead of
  `IExecutionSessionFactory<TSession>` in standard worker and pool DI
  registrations.
- **Execution deadline extension overloads (`EX-03`):**
  `ExecutionDispatcherExtensions` adds `ExecuteAsync` and `ExecuteValueAsync`
  (void and `TResult`, with and without `ExecutionRequestOptions`) overloads
  accepting `TimeSpan timeout` on `IExecutionDispatcher<TSession>`. Deadlines
  bound startup, queueing, and execution waits without adding abstract interface
  members; queued expired items never run; caller cancellation preserves the
  exact caller `CancellationToken` while deadline expiry throws
  `TimeoutException`; in-flight synchronous native work keeps the worker/session
  occupied and retains its linked cancellation source until completion before
  reusing uncancelled `CancellationTokenSource` instances on `.NET 6+`.
- **Hosting health checks and readiness snapshot fields (`EX-04`):**
  extended `ExecutionWorkerSnapshot` (`IsInitialized`, `IsDisposed`) and
  `ExecutionWorkerPoolSnapshot` (`IsInitialized`, `IsDisposed`,
  `InitializedWorkerCount`, `FaultedWorkerCount`) while preserving existing
  constructors, and added `ExecutionHealthCheckOptions`,
  `ExecutionWorkerHealthCheck<TSession>`,
  `ExecutionWorkerPoolHealthCheck<TSession>`,
  `AddExecutionWorkerHealthCheck<TSession>`, and
  `AddExecutionWorkerPoolHealthCheck<TSession>` in
  `AdaskoTheBeAsT.Interop.Execution.Hosting`. Health checks report `Unhealthy`
  before eager initialization finishes, after disposal, on startup/total worker
  faults, `Degraded` on partial pool worker loss or when `QueueDepth` reaches
  `QueueDepthWarningThreshold`, and `Healthy` otherwise.
- **Pre-thread startup callback (`EX-06`):**
  optional `Action? BeforeThreadStart` on `ExecutionWorkerOptions` and
  `ExecutionWorkerPoolOptions` (propagated through option snapshots and DI).
  Runs synchronously on the caller before dedicated worker threads are created,
  configured for STA, and started, running once per pool startup attempt before
  any worker thread spawns.
- **Typed `ExecutionAdmissionRejectedException` (`EX-07`):**
  `public sealed class ExecutionAdmissionRejectedException : InvalidOperationException`
  carrying `WorkerName`, `QueueCapacity`, and `DefaultMessage`
  (`"The worker admission capacity is exhausted."`), emitted by both
  `ExecutionWorker<TSession>` and `ExecutionWorkerPool<TSession>` across `Task`
  and `ValueTask` submissions when `QueueCapacity > 0` is saturated (with
  `.NET Framework` `[Serializable]` round-trip support).
- **Automatic `IExecutionDispatcher<TSession>` forwarding and validated
  `IServiceProvider` options in DI and Hosting (`EX-08`):**
  `AddExecutionWorker<TSession>` and `AddExecutionWorkerPool<TSession>` now
  forward `IExecutionDispatcher<TSession>` via `TryAddSingleton`, add
  `Action<IServiceProvider, ExecutionWorkerOptions>` and
  `Action<IServiceProvider, ExecutionWorkerPoolOptions>` overloads (mirrored on
  `AddExecutionWorkerHostedService<TSession>` and
  `AddExecutionWorkerPoolHostedService<TSession>`), expose public `Validate()`
  methods on `ExecutionWorkerOptions` and `ExecutionWorkerPoolOptions`, and wire
  `IValidateOptions<T>` with `.ValidateOnStart()` so invalid options fail fast
  during `IHost.StartAsync`.
- **`DelegateExecutionSessionFactory<TSession>` and inline delegate DI/Hosting
  registration (`EX-09`):**
  `DelegateExecutionSessionFactory<TSession>` (deriving from
  `ContextualExecutionSessionFactory<TSession>`) supports simple and contextual
  session creation/disposal lambdas with automatic `(session as IDisposable)?.Dispose()`
  fallback, paired with inline `createSession` / `disposeSession` registration
  overloads in `Execution.DependencyInjection` and `Execution.Hosting`.
- **Companion `AdaskoTheBeAsT.Interop.Execution.AspNetCore` package (`EX-10`,
  `net11.0;net10.0`):**
  zero-third-party-dependency ASP.NET Core integration shipping
  `ExecutionAspNetCoreOptions`, `ExecutionEndpointFilter`
  (`WithExecutionExceptionHandling` on `RouteHandlerBuilder` and
  `RouteGroupBuilder`), `ExecutionExceptionHandler : IExceptionHandler`
  (`AddExecutionExceptionHandler`), AOT-safe source-generated
  `ExecutionWorkerDiagnosticsDto` and `ExecutionWorkerPoolDiagnosticsDto`
  (`FaultType` instead of raw `Exception`, avoiding `MethodBase` serialization
  failures and stack-trace leaks), `ExecutionAspNetCoreJsonSerializerContext`,
  `AddExecutionAspNetCoreJson()`, `MapExecutionWorkerDiagnostics<TSession>()`,
  `MapExecutionWorkerPoolDiagnostics<TSession>()`, and
  `MapExecutionHealthProbes()`.
- **Worker-thread `MaxStackSize`, `OnWorkerThreadStart`, and
  `CreateWorkerThreadScope` (`EX-11`):**
  configurable dedicated-thread `MaxStackSize` (`>= 0`) plus once-per-thread
  `OnWorkerThreadStart` (`Action?` / `Action<int>?`) and worker-lifetime
  `CreateWorkerThreadScope` (`Func<IDisposable?>?` /
  `Func<int, IDisposable?>?`) on `ExecutionWorkerOptions` and
  `ExecutionWorkerPoolOptions`, running on the dedicated STA/MTA thread before
  initial session creation, surviving session recyclings, and disposing on the
  same worker thread strictly after final `DisposeSession()`.
- [2.x to 3.0.0 migration guide](docs/migration-3.0.0.md) and Architecture
  Decision Records [ADR-0011](docs/adr/0011-net11-target-framework-matrix.md),
  [ADR-0012](docs/adr/0012-contextual-session-lifecycle.md),
  [ADR-0013](docs/adr/0013-before-thread-start-hook.md),
  [ADR-0014](docs/adr/0014-execution-deadline-extensions.md),
  [ADR-0015](docs/adr/0015-hosting-health-checks-and-readiness-snapshots.md),
  [ADR-0016](docs/adr/0016-typed-admission-rejected-exception.md),
  [ADR-0017](docs/adr/0017-dispatcher-forwarding-and-validated-di-options.md),
  [ADR-0018](docs/adr/0018-delegate-execution-session-factory.md),
  [ADR-0019](docs/adr/0019-aspnetcore-execution-integration-and-safe-diagnostics.md),
  and [ADR-0020](docs/adr/0020-worker-thread-stack-size-and-thread-affine-scopes.md).

### Changed

- Updated `global.json` to `.NET SDK 11.0.100` with
  `Microsoft.Testing.Platform`, `<LangVersion>14.0</LangVersion>`, and package
  version `3.0.0` in `Directory.Build.props`.
- Updated `.NET Framework` package dependencies (`System.Threading.Channels`,
  `System.Diagnostics.DiagnosticSource`, and `Microsoft.Extensions.*`) and
  `net11.0` `Microsoft.Extensions.*` dependencies to `[11.0.0, 12.0.0)`, raised
  `net10.0` `Microsoft.Extensions.*` floors to `[10.0.15, 11.0.0)`, and added
  `Microsoft.Extensions.Diagnostics.HealthChecks` to
  `AdaskoTheBeAsT.Interop.Execution.Hosting`.
- Updated analyzer and test-project dependencies (`Meziantou.Analyzer`
  `3.0.341`, `Microsoft.CodeAnalysis.*` `5.12.0`,
  `Microsoft.CodeAnalysis.NetAnalyzers` `11.0.100`, `SonarAnalyzer.CSharp`
  `10.36.0.15337`, `StyleCop.Analyzers` `1.3.180`, `Microsoft.NET.Test.Sdk`
  `18.12.0`, `Microsoft.Testing.Extensions.GitHubActionsReport` `2.5.3`,
  `xunit.v3` `4.0.3`, and `xunit.analyzers` `2.3.0`).

### Regression coverage

- Unit and integration tests across `net11.0`, `net10.0`, `net481`, `net48`, and
  `net472` (plus `net11.0` and `net10.0` for `Execution.AspNetCore.Test`) cover
  contextual lifecycle generations, `DelegateExecutionSessionFactory`, failure
  handling, two concurrent STA/MTA pools over 50+ recycles per slot,
  `BeforeThreadStart`, `MaxStackSize`, `OnWorkerThreadStart`, and
  `CreateWorkerThreadScope` ordering/affinity, eager startup readiness
  (`EX-02`), CAS `QueueCapacity` admission and typed
  `ExecutionAdmissionRejectedException` (`EX-05`, `EX-07`), deadline
  boundary/cancellation/race semantics, `IExecutionDispatcher<TSession>` DI
  forwarding and `ValidateOnStart` (`EX-08`), Hosting health-check state
  transitions, and ASP.NET Core `TestServer` filter/exception-handler HTTP
  mappings and strict source-generated `/api/diagnostics` serialization under
  worker faults (`EX-10`).

## [2.2.0]

Adds `ExecuteValueAsync` to the worker and pool interfaces, supports resolving
custom `IWorkerScheduler<TSession>` instances from DI, hardens diagnostics
worker registration and bounded queue admission, cleans up analyzer findings,
and updates dependencies and build tooling across all three packages.

### Added

- `IExecutionDispatcher<TSession>` shared base interface inherited by
  `IExecutionWorker<TSession>` and `IExecutionWorkerPool<TSession>`, unifying
  `WorkerFaulted`, `QueueDepth`, `Name`, `Initialize`, `InitializeAsync`,
  `ExecuteAsync`, and `ExecuteValueAsync` (both void and `TResult`-returning
  overloads) so consumers injecting the interfaces via DI can use the pooled
  `ValueTask` execution path without casting to concrete types.
- `AddExecutionWorkerPool<TSession>` in
  `AdaskoTheBeAsT.Interop.Execution.DependencyInjection` now resolves an
  optional `IWorkerScheduler<TSession>` from the `IServiceProvider` and passes
  it to `ExecutionWorkerPool<TSession>`.

### Fixed

- `ExecutionDiagnostics` now tracks `ExecutionWorker<TSession>` registrations
  through a `WeakReference<T>` instead of a strong closure over the worker
  instance, preventing `ExecutionDiagnostics.Shared` (or custom diagnostics
  scopes) from rooting undisposed workers in memory and pruning collected
  registrations during metric observation.
- Bounded queue admission (`ExecutionWorkerOptions.QueueCapacity > 0`) in
  `ExecutionWorker<TSession>` now uses a compare-and-swap (CAS) loop instead of
  increment-then-rollback, ensuring `QueueDepth` and LeastQueued scheduling
  snapshots never observe a transient over-count above `QueueCapacity` during
  concurrent capacity rejections.
- Cleaned up internal analyzer findings and removed their `#pragma warning disable`
  suppressions: initialized `ExecutionWorkItem<TResult>.Task` in the constructor
  (`VSTHRD003`), exposed `ExecutionDiagnostics.QueueDepthGauge` internally
  (`IDE0052` / `S1144` / `S4487`), simplified thread-name pattern matching in
  `ExecutionWorker<TSession>.CreateThreadName()` (`S8969`), and moved
  `ManualResetValueTaskSourceCore<T>.RunContinuationsAsynchronously` setup into
  the `PooledVoidExecutionWorkItem` and `PooledValueExecutionWorkItem`
  constructors (`CC0121`).

### Changed

- Raised Microsoft.Extensions dependency minimums in the DependencyInjection
  and Hosting packages from `10.0.12` to `10.0.13` for .NET 10 and .NET Framework,
  and from `9.0.20` to `9.0.21` for .NET 9. Existing upper bounds and .NET 8
  dependencies are unchanged.
- Raised `System.Threading.Channels` and `System.Diagnostics.DiagnosticSource`
  dependency minimums from `10.0.12` to `10.0.13` for .NET Framework in the core
  package, retaining the existing upper bounds.
- Updated analyzer dependencies (`AdaskoTheBeAsT.CodeCracker.CSharp` to
  `1.1.0.270`, `Meziantou.Analyzer` to `3.0.316`,
  `Microsoft.CodeAnalysis.NetAnalyzers` to `10.0.402`,
  `Microsoft.VisualStudio.Threading.Analyzers` to `18.12.1`,
  `Roslynator.*` to `5.0.1`, `SonarAnalyzer.CSharp` to `10.35.0.4138`, and
  `StyleCop.Analyzers` to `1.3.151-beta`) and aligned test-project package
  versions (`Microsoft.NET.Test.Sdk` `18.11.0`,
  `Microsoft.Testing.Extensions.GitHubActionsReport` `2.5.1`, `Moq` `4.21.0`,
  `xunit.v3` `4.0.2`, `xunit.analyzers` `2.2.0`, and `xunit.runner.visualstudio`
  `4.0.1`).

## [2.1.0]

A dependency and build-tooling update for all three packages. Public APIs and
the six-target framework matrix are unchanged from 2.0.0.

### Changed

- Raised Microsoft.Extensions dependency minimums in the DependencyInjection
  and Hosting packages from `10.0.11` to `10.0.12` for .NET 10 and .NET Framework,
  and from `9.0.19` to `9.0.20` for .NET 9. Existing upper bounds and .NET 8
  dependencies are unchanged.
- Raised `System.Threading.Channels` and `System.Diagnostics.DiagnosticSource`
  dependency minimums from `10.0.11` to `10.0.12` for .NET Framework in the core
  package, retaining the existing upper bounds.
- Aligned test-project dependency versions with the package updates.
- Updated the .NET SDK in `global.json` from `10.0.400` to `10.0.401`.
- Updated `Meziantou.Analyzer` from `3.0.217` to `3.0.231` and
  `Microsoft.CodeAnalysis.NetAnalyzers` from `10.0.400` to `10.0.401`.

## [2.0.0]

A correctness and lifecycle upgrade for applications using dedicated-thread
native or COM sessions. Compared with tagged 1.0.0, this release makes pooled
completion safe, aligns Task/ValueTask recovery, makes teardown waits reliable,
and adds explicit overload and shutdown policies.

**Breaking change:** the minimum supported .NET Framework version is now 4.7.2.
This framework support change is the reason for the major version. Existing
public signatures are retained on supported targets, but completion timing,
fault-event ordering, option mutation, and validation also change. See the
[migration guide](docs/migration-2.0.0.md) for retargeting and upgrade steps.

### Removed

- **.NET Framework 4.6.2, 4.7, and 4.7.1 support** (`net462`, `net47`, `net471`)
  from all three packages and their test projects. The supported matrix is now
  six targets: `net10.0`, `net9.0`, `net8.0`, `net481`, `net48`, and `net472`.
  Applications on removed targets must retarget to .NET Framework 4.7.2 or
  later before upgrading, or remain on 1.0.0. Modern .NET targets are unchanged.

### Fixed

- **Safe pooled completion.** The worker stages results, applies lifecycle policy
  and diagnostics, and publishes completion as its last access to the item.
  Consumers no longer return a source to the pool while the producer still uses
  it. Pending/stale-token result access does not recycle the source; ValueTasks
  still require exactly one observation.
- **Task/ValueTask failure parity.** Pooled delegate errors now reach the same
  recovery and telemetry path as Task errors, including
  `RecycleSessionOnFailure`. An `OperationCanceledException` without cancellation
  requested on the request token is a fault on both paths.
- **Cleanup is part of request completion.** A request waits for any required
  recycle teardown. If teardown fails after a successful delegate, the request
  and worker fault. If both fail, the request keeps the delegate exception and
  `Fault` exposes the terminal cleanup error. Replacement-session creation
  failures also terminate the worker.
- **Reliable external disposal joins.** Repeated worker/pool `DisposeAsync()`
  calls await actual teardown, including after reentrant shutdown or a timed-out
  synchronous `Dispose()`. Startup cancellation callbacks cannot block
  `DisposeAsync` before it returns its join operation.
- **Non-blocking cold submissions and correct queue accounting.** Async
  submissions no longer wait synchronously for initial session creation.
  Requests admitted during startup retain per-worker FIFO order; queue depth is
  accounted before publication, preventing transient negative values.
- **Fault publication before notification.** The first terminal fault is latched
  and admission closed before `WorkerFaulted` runs on the thread pool.
  Subscriber exceptions are contained. Pools continue forwarding final teardown
  faults, even when notifications arrive after disposal.
- **Best-effort telemetry.** Throwing activity/metric listeners cannot orphan or
  fail a request. Execution spans capture the submitting activity context rather
  than inheriting the worker thread's startup context.
- **Pool ownership checks and rollback.** Custom schedulers receive a read-only
  worker list and must return an actual pool member. Partial construction
  disposes previously created workers and unregisters their diagnostics.
- **Hosted shutdown deadlines.** Worker and pool `StopAsync(token)` cancel their
  wait with `OperationCanceledException` if the host deadline expires before
  cleanup completes. Cleanup continues; a later disposal can still join it.

### Added

- **`QueueCapacity`** on worker and pool options (`0` = unlimited). Limits waiting
  requests, including during startup, but excludes the active request. Excess
  submissions return faulted Task/ValueTask results with
  `InvalidOperationException`. Capacity is per worker; a pool does not retry
  another worker after rejection.
- **`ExecutionShutdownMode`** with `Drain` (default) and `CancelPending`, selected
  through `ShutdownMode` on worker and pool options. `CancelPending` skips work
  not yet started; neither mode forcibly interrupts running delegates.
- [Migration guide](docs/migration-2.0.0.md) and
  [ADR-0010](docs/adr/0010-worker-completion-and-lifecycle.md) documenting the
  completion, cancellation, admission, and shutdown contracts.

### Changed

- Worker/pool options are validated and copied at construction. Changing the
  original options object no longer reconfigures a live instance.
- `DisposeTimeout` above `int.MaxValue` milliseconds is rejected during
  validation, rather than reaching an invalid synchronous wait. Use
  `Timeout.InfiniteTimeSpan` for an unlimited wait.
- Canceling `InitializeAsync(token)` abandons only that caller's wait, including
  for pools. It does not stop shared startup; disposal separately requests
  cancellation of initial session creation.

### Regression coverage

- Worker correctness tests cover completion after cleanup, failure/cancellation
  parity, session lifecycle errors, external/reentrant disposal, startup FIFO,
  startup-wait cancellation, queue depth/capacity, option snapshots, pool
  membership, fault notification, and diagnostic listener failures.
- Pooled work-item tests cover pending/stale access and publication ownership.
- Hosted shutdown tests cover deadlines before and during the stop wait for
  workers and pools. These tests target .NET 8/9/10 and .NET Framework
  4.7.2/4.8/4.8.1; this
  entry does not claim a new coverage percentage or benchmark result.

### Upgrade summary (1.0.0 vs. 2.0.0)

| If your application... | What could go wrong in 1.0.0 | What 2.0.0 improves |
| --- | --- | --- |
| Uses `ExecuteValueAsync` under load | A caller could return a pooled source while the worker still used it; delegate failures bypassed worker recovery. | Completion is the worker's last access to the item. Task and ValueTask requests share failure, cancellation, recycling, and outcome reporting. |
| Recycles native sessions | A request could report success before required teardown finished. | Awaiting the request includes recycle teardown. Cleanup failures become observable instead of looking like successful work. |
| Submits work before initialization finishes | An async submission could block its calling thread on session creation. | Submissions enqueue without waiting for creation and retain per-worker FIFO order. Startup failures settle the returned requests. |
| Shuts down from several places | A repeated or reentrant disposal could make an external caller think teardown was already complete. | Every external `DisposeAsync()` joins actual teardown, even after a synchronous disposal timeout. |
| Receives bursts of work | Admission was unbounded. | Opt into `QueueCapacity` to limit waiting requests and reject excess work explicitly, including during startup. |
| Needs a shutdown policy | Pending-work handling was not an explicit choice. | Choose `Drain` or `CancelPending`. Hosted shutdown also observes the host's cancellation deadline without canceling cleanup. |
| Relies on faults and tracing | Fault handlers ran on the owning thread before `Fault` was published; listener errors could disrupt execution. | Fault state is latched before off-thread notification. Listener exceptions are contained, and spans use the submitting request's activity context. |
| Reuses options or custom pool schedulers | Later option mutations could alter live behavior; a scheduler could select a foreign concrete worker. | Workers snapshot configuration, pools reject non-members, and partial pool construction rolls back earlier workers. |

### Scope

Pooled ValueTasks on all TFMs, shared-factory pool constructors, snapshots,
scoped diagnostics, and DI option isolation were already present in **1.0.0**.
They are not new 2.0.0 features. Native execution is still synchronous and
cooperatively canceled; STA does not supply a message pump, and worker sessions
do not isolate process-global native state.

## [1.0.0]

Initial public release of the `AdaskoTheBeAsT.Interop.Execution` family.
The development notes below were already included in the `v1.0.0` tag.
Historical fault/completion behavior described here is superseded by the
2.0.0 corrections above. The nine-target framework lists in this historical
section describe 1.0.0, not the current six-target support matrix.

### Added

#### `AdaskoTheBeAsT.Interop.Execution` (core)

- **Pooled `ExecuteValueAsync` hot path on every supported TFM.**
  `ExecutionWorker<TSession>` and `ExecutionWorkerPool<TSession>` expose
  instance `ExecuteValueAsync` overloads backed by pooled
  `IValueTaskSource<TResult>` / `IValueTaskSource` work items
  (`ManualResetValueTaskSourceCore<T>`). The `IValueTaskSource` primitives
  ship natively from `net8.0+` and are available on `net462`..`net481`
  through the `System.Threading.Tasks.Extensions` NuGet facade (pulled
  in transitively by `System.Threading.Channels`), so the same pooled
  code path runs on all nine TFMs — no `Task` → `ValueTask` wrapper
  fallback anywhere, and no public `ExecutionWorkerValueTaskExtensions`
  static class to duplicate the API surface. Pool reuse avoids source/Task
  allocations, not all possible allocations. Completion ownership was corrected
  in 2.0.0.
  See [`docs/adr/0007-zero-alloc-value-task-source.md`](docs/adr/0007-zero-alloc-value-task-source.md).
- **`ExecutionWorkerPool<TSession>` single-factory constructors.** Two new
  overloads accept a single `IExecutionSessionFactory<TSession>` that is
  shared across every pool worker, eliminating the `Func<int, factory>`
  boilerplate at call sites that do not need per-worker isolation. The
  original per-index factory constructors remain for callers that do.
  See [`docs/adr/0008-uniform-snapshot-surface.md`](docs/adr/0008-uniform-snapshot-surface.md).
- **Unified `Name` / `GetSnapshot` observability surface** on both worker
  and pool:
  - `IExecutionWorker<TSession>.Name` and `IExecutionWorkerPool<TSession>.Name`;
  - `ExecutionWorkerSnapshot` (public `readonly struct`) with `Name`,
    `QueueDepth`, `IsFaulted`, `Fault`;
  - `ExecutionWorkerPoolSnapshot` (public `readonly struct`) with `Name`,
    `WorkerCount`, aggregate `QueueDepth`, `IsAnyFaulted`, and an
    index-aligned `IReadOnlyList<ExecutionWorkerSnapshot> Workers`;
  - `IExecutionWorker<TSession>.GetSnapshot()` and
    `IExecutionWorkerPool<TSession>.GetSnapshot()` capture all fields in a
    single call for convenient reporting. Queue depth is instantaneous, and
    pool snapshots sample workers sequentially, not as an atomic pool-wide view.
- **Scoped `ExecutionDiagnostics`** public class replaces the previous
  process-wide static diagnostics class. `ExecutionDiagnostics.Shared` is a
  lazy singleton that continues to emit under
  `ExecutionDiagnosticNames.SourceName`, so every existing OpenTelemetry /
  `MeterListener` / `ActivityListener` subscriber by that name is unaffected.
  New overloads on both `ExecutionWorkerOptions` and
  `ExecutionWorkerPoolOptions` accept a custom `ExecutionDiagnostics` scope;
  workers wired to a custom scope do not contribute measurements to
  `Shared`, removing the parallel-test-host race on the previously shared
  `Counter<long>` / `ObservableGauge<int>` state.
  See [`docs/adr/0009-scoped-execution-diagnostics.md`](docs/adr/0009-scoped-execution-diagnostics.md).

### Quality

- **SonarCloud PR sweep (round 2) — 29 additional INFO-severity findings
  addressed.** Modern-BCL suggestions that target `net6.0+` / `net7.0+` /
  `net8.0+` are adopted on the matching TFMs via `#if` preprocessor
  guards while legacy `net462`..`net481` keeps the explicit-throw fallback,
  so nothing is regressed on older frameworks:
  - **`CA1510` (13 findings).** `ArgumentNullException.ThrowIfNull` on
    `net8.0+`, explicit `throw new ArgumentNullException(nameof(x))` on
    `net462`..`net7.0` in `ExecutionWorker`, `ExecutionWorkerPool`,
    `ExecutionDiagnostics`, `RoundRobinWorkerScheduler`,
    `LeastQueuedWorkerScheduler`, `ExecutionWorkerServiceCollectionExtensions`,
    `ExecutionWorkerHostingExtensions`.
  - **`CA1513` (2 findings).** `ObjectDisposedException.ThrowIf` on
    `net7.0+`, explicit `throw new ObjectDisposedException(TypeName)`
    otherwise — `ExecutionWorker.ThrowIfDisposed`,
    `ExecutionWorkerPool.ThrowIfDisposed`.
  - **`CA2263` (1 finding).** `Enum.IsDefined<TEnum>(TEnum)` generic
    overload on `net5.0+`, non-generic `Enum.IsDefined(Type, object)`
    otherwise — `ExecutionWorkerPoolOptions` validation.
  - **`MA0042` / `MA0040` (src — 2 findings).** Extended existing
    `VSTHRD002` / `VSTHRD103` scoped pragmas in `ExecutionWorker` to
    cover the related Meziantou cancellation rules, with the reasoning
    comments expanded to document why the sync `Cancel()` and the
    no-token `disposeTask.Wait(timeout)` are the correct primitives
    inside the non-async `DisposeAsync` / sync-disposal paths.
  - **Test-side `MA0040` (7 findings).** Passed
    `TestContext.Current.CancellationToken` (xUnit v3, `net8.0+`) or
    `CancellationToken.None` (xUnit v2, legacy TFMs) through a
    preprocessor-guarded local to the relevant `ExecuteAsync` /
    `ExecuteValueAsync` calls in `ExecutionWorkerTest`. The two
    `ManualResetEventSlim.Wait(TimeSpan)` sites inside a session-factory
    delegate in `ExecutionWorkerPoolTest` stay under a scoped
    `MA0040` pragma because the callback signature has no token.
  - **Test-side `MA0042` / `RCS1261` (3 findings).** The two intentionally
    synchronous `Fact` methods in `ExecutionWorkerPoolTest`
    (`IsAnyFaulted_ShouldBeFalseForHealthyPool`,
    `SetWorkerThreadForTesting_ShouldThrowWhenWorkerThreadIsNull`) and
    the single sync assertion block in `ExecutionWorkerTest`
    (`InitializeAsync_ShouldReturnCancelledTaskForPreCancelledTokenAsync`)
    keep `using var` + `Cancel()` under scoped pragmas because
    `await using` / `CancelAsync` would force them to become async and
    invalidate the sync-return assertions.
  - **`IDE0350` (2 findings).** Two `ActivityListener.Sample` ref-lambdas
    in `ExecutionWorkerTest` stay under a scoped pragma because the
    analyzer's suggested simplification cannot compile against the
    `SampleActivity` delegate signature (`ref ActivityCreationOptions<ActivityContext>`).

- **SonarCloud PR sweep — 123 INFO-severity findings addressed.** All
  open code-smells reported on the pull request were either fixed or
  intentionally suppressed with explanatory comments. Highlights:
  - **Async-dispose preference (60 findings: `MA0042` + `RCS1261`).**
    Converted `using var worker = new ExecutionWorker<T>(...)` and
    `using var workerPool = new ExecutionWorkerPool<T>(...)` to
    `await using` in every async test method. The two intentional
    `Dispose()` timeout tests keep sync disposal under file-scoped
    pragmas (`MA0042`, `RCS1261`, `IDISPxxx`, `VSTHRD103`, `S6966`,
    `S125`) because they specifically exercise the synchronous
    timeout branch.
  - **Primary constructors (`IDE0290`, 11 findings).** `ExecutionWorkerHostedService`,
    `ExecutionWorkerPoolHostedService`, `ExecutionWorker.ExecutionWorkItem<T>`
    nested class, `ExecutionWorkerRegistration`, `ExecutionWorkerSnapshot`,
    `WorkerFaultedEventArgs`, plus test sessions (`IntegrationSession`,
    `DiTestSession`, `DiSecondTestSession`, `HostedTestSession`,
    `MeterSnapshot.RecordedMeasurement`) all moved to primary
    constructors with field-style initializers that preserve every
    `ArgumentNullException` guard.
  - **Auto-properties (`RCS1085`, 3 findings).** `ExecutionDiagnostics`
    converted `_activitySource`, `_operationsCounter`, and
    `_sessionRecyclesCounter` private fields into auto-implemented
    properties.
  - **FluentAssertions style (`FAA0001`, 9 findings).** Replaced
    `result.Should().BeGreaterThan(0)` with `result.Should().BePositive()`
    and replaced `observedSessionIds[i].Should().Be(x)` with
    `observedSessionIds.Should().HaveElementAt(i, x)`.
  - **Collection initializers (`IDE0028` / `IDE0300` / `IDE0301`,
    8 findings).** `Array.Empty<T>()` and explicit `new[] { ... }`
    occurrences in scheduler tests, `ExecutionWorkerPoolSnapshot`'s
    `EmptyWorkers` field, and `MeterSnapshot._measurements` switched
    to the `[]` collection-expression syntax.
  - **`ValueTask` discards (`CA2012`, 5 findings).** Pragma-suppressed
    around the explicit-throw assertions in
    `ExecuteValueAsync_ShouldThrowWhenActionDelegateIsNull`,
    `ExecuteValueAsync_ShouldThrowObjectDisposedExceptionAfterDispose`,
    and the foreign-scheduler / null-scheduler pool tests, where
    the test contract is that the call throws synchronously and
    no usable `ValueTask` is ever produced.
  - **Named arguments (`MA0003`, 3 findings).** `throw new ArgumentException(...)`
    in `ExecutionWorker.Process`, `new ExecutionWorkerSnapshot(...)`
    in scheduler test stubs, and `new ManualResetEventSlim(false)`
    in dispose-timeout tests now spell parameters by name.
  - **Polyfill in canonical namespace (`IDE0130`, `MA0182`, `RCS1251`).**
    `Polyfills/IsExternalInit.cs` MUST live in
    `System.Runtime.CompilerServices` for the C# compiler to
    recognize it as the init-only marker on legacy `net46x` / `net47x` /
    `net48x` TFMs; the three rules are pragma-suppressed at file
    scope with an inline justification comment.
  - **Documentation langword (`MA0154`, 2 findings).** `ExecutionWorkerOptions`
    and `ExecutionWorkerPoolOptions` use `<see langword="new"/>`
    instead of `<c>new</c>` in their summaries.
  - **Misc fixes:** unused `workerIndex` parameter in
    `ExecutionWorkerServiceCollectionExtensions` lambda renamed to
    `_` (`RCS1163`); cancellation overload added to
    `TaskCompletionSource.TrySetCanceled` in `ExecutionHelpers`
    polyfill (`MA0040`); culture-invariant `int.ToString` in
    interpolated assertion message (`MA0076`); `if/else if` ladder
    in `Initialize_ShouldDisposeAlreadyStartedWorkers...` test
    rewritten as a `switch` (`CC0019`); single-statement lambdas in
    multi-threaded / value-task tests collapsed to expression-bodied
    form (`RCS1021`); `IDE0042` deconstructed `requiredTags` foreach
    in `MeterSnapshot.MatchesTags`; `RCS1118` upgraded
    `expectedSessionCount` to a `const` in
    `SessionRecyclingExecutionWorkerTest`; `RCS1205` reordered
    named arguments in `MultiThreadedExecutionWorkerTest`; `CA1806`
    discarded `new ExecutionDiagnostics(...)` in
    `ScopedDiagnosticsTest` lambdas (with `IDISP004` co-suppressed
    because the constructor throws before producing a disposable).
- **Quality Gate: OK.** All 6 conditions passed; 100 % new-code
  coverage; A ratings on Reliability, Maintainability, and Security.

### Tests

- **Coverage raised further from ~92% to ~96.5% overall** by adding a second
  round of 17 tests targeting the remaining defensive branches:
  - `ExecutionWorker.InitializeAsync` pre-cancelled token fast-path
    (`Task.FromCanceled`).
  - `ExecutionWorker.SetFatalFailure` double-fire idempotency — the
    `WorkerFaulted` event raises exactly once thanks to the CAS in
    `RaiseFaultedOnce`.
  - `ExecutionWorker.ProcessWorkItem` success + failure paths under a
    registered `ActivityListener` (both `Activity.Status = Ok` and
    `Activity.Status = Error` branches of the `SetStatus` calls).
  - Synchronous `ExecutionWorker.Dispose` + `ExecutionWorkerPool.Dispose`
    timeout branches: a blocking `IExecutionSessionFactory` wedges the
    worker thread; `Dispose` abandons the wait after
    `DisposeTimeout` without throwing.
  - `ExecutionWorkerPool.IsAnyFaulted` returns `false` for a healthy pool
    (post-loop `return false` branch).
  - `ExecutionWorkerPool.SetWorkerThreadForTesting` argument-null guard.
  - Pool `ExecuteAsync` and `ExecuteValueAsync` both throw
    `InvalidOperationException("The worker scheduler returned null.")`
    when a custom scheduler violates the contract.
  - Direct unit tests on internal pooled work items covering:
    explicit non-generic `IValueTaskSource` interface on
    `PooledValueExecutionWorkItem<,>` (`GetStatus` / `OnCompleted` /
    `GetResult`), `TrySetCanceled` → cancelled `ValueTask(<T>)`, the
    stale-token guard in `GetResult` (`token != Version` mismatch), the
    defensive `_action is null` branch (rented with a null delegate),
    and the `Options` + `CancellationToken` property accessors.
- **Coverage raised from ~86% to ~92% overall** by adding ~45 focused tests:
  - `TrivialCoverageTest` and `DiagnosticsAndHelpersTest` cover all the
    small defensive branches in `ExecutionWorkerOptions` /
    `ExecutionWorkerPoolOptions` (negative `DisposeTimeout`, undefined
    `SchedulingStrategy`, fresh-instance `Default`),
    `WorkerFaultedEventArgs` (null-exception guard), `ExecutionHelpers`
    (null-action guard), `ExecutionWorkerRegistration` (null-accessor
    guard), `ExecutionDiagnostics` (null/whitespace source name,
    idempotent Dispose, no-op Dispose on `Shared`, null-registration
    guards), `ExecutionWorkerPoolSnapshot` (null-workers fallback,
    aggregation), and both `RoundRobinWorkerScheduler` /
    `LeastQueuedWorkerScheduler` (null / empty / single-worker /
    all-faulted / healthy-lowest-depth paths).
  - New `ExecutionWorkerHostingExtensionsTest` covers the two
    `services is null` guards.
  - New null / pre-cancelled / post-dispose / channel-closed tests for
    `ExecutionWorker.ExecuteValueAsync` (void + `TResult`).
  - Pool-level tests now exercise the shared-factory constructor
    (with and without an explicit scheduler), `ExecuteValueAsync` void
    and `TResult` routing through `SelectConcreteWorker`, and the
    foreign-worker `InvalidOperationException` branch via a custom
    `IExecutionWorker<T>` stub that is deliberately not an
    `ExecutionWorker<T>`.
  - DI-level tests now cover the `IOptionsFactory<T>` fallback branch
    (by removing the open-generic `IOptionsMonitor<>` descriptor
    before building the provider), the unnamed-`IOptions<T>` fallback
    when no configure delegate is supplied, and the
    `ExecutionWorkerOptions.Default` fallback when nothing at all is
    registered. Same coverage is added for the pool pipeline.

### Removed

#### `AdaskoTheBeAsT.Interop.Execution` (core)

- **`ExecutionWorkerValueTaskExtensions` public static class** — deleted.
  Its only job was to dispatch `.ExecuteValueAsync(...)` calls on
  `IExecutionWorker<T>` / `IExecutionWorkerPool<T>` to the concrete type's
  instance method when on `net8.0+`, and on older TFMs to wrap
  `ExecuteAsync(...)`'s `Task` in a `ValueTask` as a best-effort ergonomic
  fallback (not zero-alloc). Now that the instance `ExecuteValueAsync`
  overloads are unconditionally available on every TFM, the extension
  added nothing but a second public-API surface and a `Task → ValueTask`
  wrapper on the slow path for third-party `IExecutionWorker<T>`
  implementations — callers can write `new ValueTask(worker.ExecuteAsync(...))`
  themselves with identical semantics.

### Fixed

#### `AdaskoTheBeAsT.Interop.Execution` (core)

- **Historical `WorkerFaulted` / `IsFaulted` publication ordering (1.0.0 only).**
  `ExecutionWorker<TSession>.SetFatalFailure` dispatched the `WorkerFaulted`
  event *before* writing the fault through
  the volatile `_fatalFailure` field. This establishes a happens-before
  chain so any observer that sees `IsFaulted == true` (or
  `IsAnyFaulted == true` on a pool) has also seen every `WorkerFaulted`
  subscriber complete. The previous ordering made it possible for a caller
  polling `IsFaulted` to read `true` during the narrow window between the
  volatile write and the event dispatch, and assert on subscriber state
  that had not yet been produced. `WorkerFaultedEventArgs` still carries
  the exception, so event handlers do not rely on `IsFaulted` / `Fault`
  inside their own scope. **2.0.0 replaces this ordering:** fault state is
  published first, and notification runs asynchronously on the thread pool.
- **`ExecutionWorkerPool<TSession>.Dispose` / `DisposeAsync` now share a
  single in-flight drain `Task`.** Previously a caller whose synchronous
  `Dispose()` timed out via `DisposeTimeout` would have the `_asyncDisposed`
  interlocked flag flipped to 1, so any subsequent `await pool.DisposeAsync()`
  became an instant no-op even though the background drain was still
  running. The pool now caches the dispose `Task` on first invocation
  behind `_disposeLock`, and both the sync and async paths await the same
  instance — callers who await `DisposeAsync()` after a timed-out
  `Dispose()` correctly observe drain completion (or the fault) instead of
  a silent early return.
- **`MeterSnapshot.Last()` determinism.** The test helper used a
  `ConcurrentBag<RecordedMeasurement>` whose enumeration order is
  thread-local-stack-based, not insertion-ordered. `Last()` therefore
  returned whichever thread's local slot happened to be iterated last —
  non-deterministic, and the root cause of intermittent flakes on
  telemetry assertions under parallel test-host load. Replaced with a
  coarse-locked `List<T>` whose reverse-iteration returns the strictly
  last-inserted matching measurement.
- **`ExecutionWorkerOptions.Default` is no longer a mutable shared
  singleton.** Changed from `static ExecutionWorkerOptions Default { get; } = new();`
  to `static ExecutionWorkerOptions Default => new();` so every fallback
  site (null-coalescing path in `ExecutionWorker` ctor; DI extension
  fallback) receives a fresh instance. Prevents accidental global-state
  poisoning via e.g. `ExecutionWorkerOptions.Default.DisposeTimeout = TimeSpan.Zero`.
- **NuGet package metadata mismatch.** All three packages'
  `<Description>` strings, the README TFM matrix, and the DI-test
  conditional `ItemGroup` still mentioned `netstandard2.0`, which was
  dropped from `TargetFrameworks` earlier. Descriptions and metadata are
  now aligned with the actual shipping 9-TFM matrix (`net10.0`,
  `net9.0`, `net8.0`, `net481`, `net48`, `net472`, `net471`, `net47`,
  `net462`).
- **DI: `AddExecutionWorker<TSession>` / `AddExecutionWorkerPool<TSession>`
  no longer leak `configure` delegates across different `TSession` types.**
  Previously the extension called `services.Configure(configure)` which
  pushed the delegate into the single global
  `IOptions<ExecutionWorkerOptions>` (or `...PoolOptions`) pipeline, so
  multiple `AddExecutionWorker<T>(...)` calls for different `TSession`
  types stacked their delegates and produced a single merged options
  instance shared by every worker (last-wins on `Name` + union of the
  other properties). The extension now registers a *named* options entry
  keyed by `typeof(TSession).FullName`, and the factory resolves via
  `IOptionsMonitor<T>.Get(name)` so each `TSession` binding receives its
  own isolated options. Consumers who only call `AddExecutionWorker<T>`
  once (the common case) observe no behavioural change; consumers who
  pre-bind configuration to the unnamed `IOptions<T>` pipeline (i.e. do
  not pass a `configure` delegate) continue to get the existing shared
  behaviour. Two new regression tests
  (`AddExecutionWorker_ShouldIsolateOptionsAcrossDifferentSessionTypesAsync`,
  `AddExecutionWorkerPool_ShouldIsolateOptionsAcrossDifferentSessionTypesAsync`)
  pin the isolation contract.

### Initial package capabilities

#### `AdaskoTheBeAsT.Interop.Execution` (core)

- `ExecutionWorker<TSession>`: single dedicated background `Thread` that owns
  one `TSession` and serializes submitted work in FIFO order over a
  multi-writer / single-reader `System.Threading.Channels.Channel<T>`.
- `ExecutionWorkerPool<TSession>`: fan-out pool of workers, each with a
  private session and private queue.
- `IExecutionWorker<TSession>` and `IExecutionWorkerPool<TSession>` interfaces
  (both `IDisposable` + `IAsyncDisposable`) so callers can mock and DI can
  inject.
- `IExecutionSessionFactory<TSession>` seam for session create / dispose,
  always invoked on the dedicated worker thread.
- `ExecutionWorkerOptions` and `ExecutionWorkerPoolOptions` with a
  parameterless constructor plus positional constructor, `Validate()`
  invariants, and public setters so both bind via
  `Microsoft.Extensions.Options.IOptions<T>`.
- `ExecutionRequestOptions` per-call knob (`RecycleSessionOnFailure`).
- Pluggable `IWorkerScheduler<TSession>` with two built-ins:
  `RoundRobinWorkerScheduler<TSession>` and
  `LeastQueuedWorkerScheduler<TSession>` (default); faulted workers are
  skipped while at least one healthy worker remains.
- STA opt-in on Windows via `ExecutionWorkerOptions.UseStaThread`; silently
  ignored on non-Windows.
- Cooperative cancellation for both pending and in-flight work items.
- Session recycling: on opted-in failure
  (`ExecutionRequestOptions.RecycleSessionOnFailure`) and on reaching
  `MaxOperationsPerSession`.
- Terminal faulting model: `IsFaulted`, `Fault`, and a one-shot
  `WorkerFaulted` event aggregated at the pool level
  (`IsAnyFaulted`, `WorkerFaults`).
- Pooled instance `ExecuteValueAsync` overloads for callers using ValueTask.
  The earlier extension-method fallback was removed before the 1.0.0 tag.
- Synchronous `Dispose()` bounded by `DisposeTimeout`; asynchronous
  `DisposeAsync()` always waits for full drain. Reentrant `Dispose()` from
  inside a work item is safe.
- Observability via `System.Diagnostics.ActivitySource` and
  `System.Diagnostics.Metrics.Meter`:
  - activity `ExecutionWorker.Execute`
  - counters `execution.worker.operations` and
    `execution.worker.session_recycles`
  - observable gauge `execution.worker.queue_depth`
  - stable public `ExecutionDiagnosticNames` constants so telemetry
    consumers never hardcode strings.
- Multi-target matrix: `net10.0`, `net9.0`, `net8.0`, `net481`, `net48`,
  `net472`, `net471`, `net47`, `net462`. Every TFM is exercised in CI.

#### `AdaskoTheBeAsT.Interop.Execution.DependencyInjection`

- `IServiceCollection.AddExecutionWorker<TSession>(Action<ExecutionWorkerOptions>?)`
  extension.
- `IServiceCollection.AddExecutionWorkerPool<TSession>(Action<ExecutionWorkerPoolOptions>?)`
  extension.
- Options bound via `IOptions<ExecutionWorkerOptions>` /
  `IOptions<ExecutionWorkerPoolOptions>`.
- Same TFM matrix as the core package.

#### `AdaskoTheBeAsT.Interop.Execution.Hosting`

- `ExecutionWorkerHostedService<TSession>` / `ExecutionWorkerPoolHostedService<TSession>`
  `IHostedService` wrappers that call `InitializeAsync` on host start and
  `DisposeAsync` on host stop so the dedicated worker thread drains before
  the host exits.
- `AddExecutionWorkerHostedService<TSession>()` /
  `AddExecutionWorkerPoolHostedService<TSession>()` registration helpers.
- Same TFM matrix as the core package.

### Build / packaging

- `TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`,
  `ContinuousIntegrationBuild=true`, and `Deterministic=true` in CI for all
  three packages.
- Symbols shipped as `.snupkg` with Source Link and `EmbedUntrackedSources`,
  so consumers can step into library code from any debugger.
- Analyzer posture: StyleCop, SonarAnalyzer, Roslynator, Meziantou,
  Microsoft.CodeAnalysis.NetAnalyzers, Microsoft.VisualStudio.Threading,
  IDisposableAnalyzers, SecurityCodeScan, Puma.Security, AsyncFixer,
  Asyncify, CodeCracker, ConcurrencyLab.ParallelChecker, ReflectionAnalyzer;
  every suppression carries a justifying comment.

[2.2.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop/compare/v2.1.0...v2.2.0
[2.1.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop/compare/v2.0.0...v2.1.0
[2.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop/releases/tag/v1.0.0
