# 0023. Reentrancy guards, explicit shutdown modes, budget gates, and pipeline coordination

**Status:** Accepted in 6.0.0

## Context

Production native interop pipelines built on `AdaskoTheBeAsT.Interop.Execution` (such as single-thread Qt/wkhtmltox engines and bounded multi-stage conversion services) repeatedly implemented four orchestration patterns on top of `ExecutionWorker<TSession>` and `ExecutionWorkerPool<TSession>`:

1. **Reentrancy deadlock protection:** Dedicated worker threads and synchronous `BeforeThreadStart` hooks cannot safely call back into the same worker/pool or synchronously wait on its shutdown without deadlocking. Callers needed both an opt-in dispatcher policy (`RejectReentrantCalls`) and an inspectable capability interface (`IExecutionReentrancyGuard`) so outer coordinators could reject reentrant entry without downcasting.
2. **Explicit shutdown mode selection:** `DisposeAsync()` always used the options-configured `ShutdownMode`, preventing callers and `IHostedService` stop hooks from requesting `ExecutionShutdownMode.Drain` vs `ExecutionShutdownMode.CancelPending` explicitly or passing a caller-only wait `CancellationToken`.
3. **Concurrency and byte-budget admission control:** Bounded workloads needed a reusable, overflow-safe admission gate capping concurrent operation slots, aggregate reserved bytes, and per-reservation byte limits with idempotent RAII lease release.
4. **Whole-pipeline drain and teardown coordination:** Multi-stage pipelines (staging inputs -> dedicated-thread native execution -> writing outputs -> shutting down owned dispatchers) needed a single coordinator tracking in-flight pipeline leases, broadcasting `CancelPending` signals to cooperative stages, rejecting reentrant calls, and invoking teardown exactly once after every admitted stage completes.

## Decision

1. **Reentrancy Guard & Opt-In Rejection (`Execution` + `Execution.Hosting`):**
   - Add `IExecutionReentrancyGuard` exposing `bool IsReentrantThread { get; }`, implemented by both `ExecutionWorker<TSession>` and `ExecutionWorkerPool<TSession>` (alongside `IsCurrentThread`). Both track active worker threads and active synchronous `BeforeThreadStart` invocations.
   - Add `bool RejectReentrantCalls { get; set; }` (default `false`) to `ExecutionWorkerOptions` and `ExecutionWorkerPoolOptions` (propagated to pool workers) plus optional `bool? RejectReentrantCalls` preset override on `ExecutionStaPoolOptions` (`ExecutionPoolConfiguration.ConfigureStaPool`). When enabled, reentrant calls to `Initialize`, `InitializeAsync`, `Execute`, `ExecuteAsync`, `ExecuteValueAsync`, `ShutdownAsync`, `Dispose`, and `DisposeAsync` fail fast with `InvalidOperationException`.
2. **Idempotent `ShutdownAsync` (`Execution` + `Execution.Hosting`):**
   - Add `Task ShutdownAsync(ExecutionShutdownMode? shutdownMode = null, CancellationToken cancellationToken = default)` to `IExecutionDispatcher<TSession>`, implemented on `ExecutionWorker<TSession>` and `ExecutionWorkerPool<TSession>`.
   - Shutdown is idempotent: the first caller selects the effective `ExecutionShutdownMode` (or falls back to the configured `ShutdownMode`); subsequent callers join the same teardown task; cancelling `cancellationToken` abandons only the caller's wait without cancelling underlying session cleanup.
   - Add `(worker/pool, ExecutionShutdownMode shutdownMode)` constructor overloads on `ExecutionWorkerHostedService<TSession>` and `ExecutionWorkerPoolHostedService<TSession>` so `StopAsync` invokes `ShutdownAsync(shutdownMode, cancellationToken)`, while preserving the existing single-parameter constructors' `DisposeAsync()` behavior.
3. **Admission Budget Gate (`Execution`):**
   - Add `ExecutionBudgetGate`, `ExecutionBudgetLease`, and `ExecutionBudgetSnapshot` enforcing optional concurrency-slot limits (`MaxConcurrentOperations`), aggregate byte limits (`MaxTotalBytes`), and per-reservation byte limits (`MaxBytesPerReservation`) via `TryAcquireSlot`, `TryReserveBytes`, atomic `TryAcquire`, and coherent `GetSnapshot()`, with overflow-safe arithmetic and idempotent lease disposal.
4. **Whole-Pipeline Coordinator (`Execution`):**
   - Add `ExecutionPipelineCoordinator` and `ExecutionPipelineLease` providing `TryEnter` / `Enter`, `ForDispatcher<TSession>` (auto-wiring `IExecutionReentrancyGuard` and optional owned `ShutdownAsync`), `IsPendingCancellationRequested` / `ThrowIfPendingCancellationRequested`, idempotent `ShutdownAsync(ExecutionShutdownMode?, CancellationToken)`, `DisposeAsync`, and `DisposeTimeout`-bounded synchronous `Dispose`.

## Consequences

- Existing `ExecutionWorker<TSession>`, `ExecutionWorkerPool<TSession>`, and hosted-service defaults remain unchanged (`RejectReentrantCalls = false`, single-parameter hosted-service constructors keep calling `DisposeAsync()`).
- Custom `IExecutionDispatcher<TSession>` implementations must implement `ShutdownAsync(ExecutionShutdownMode? = null, CancellationToken = default)`.
- Higher-level engines such as `WkHtmlToX` can remove bespoke worker-thread reentrancy guards, budget counters, and drain/shutdown state machines in favor of tested shared primitives.
