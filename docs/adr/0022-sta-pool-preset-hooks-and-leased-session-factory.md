# 0022. Extended STA pool preset options and leased execution session factories

**Status:** Accepted in 6.0.0

## Context

ADR-0020 added `MaxStackSize`, `BeforeThreadStart`, `OnWorkerThreadStart`, and `CreateWorkerThreadScope` to `ExecutionWorkerOptions` / `ExecutionWorkerPoolOptions`, and ADR-0021 added `ExecutionPoolConfiguration.ConfigureStaPool(...)` for shared STA pool defaults. Two patterns still caused repeated boilerplate in hosted interop services:

1. Callers using `ExecutionPoolConfiguration.ConfigureStaPool(...)` had to configure the common policy in one call and then imperatively assign `MaxStackSize`, `BeforeThreadStart`, `OnWorkerThreadStart`, and `CreateWorkerThreadScope` on every pool registration. Adding optional parameters directly onto the existing 5-parameter `ConfigureStaPool` method would cause C# overload ambiguity or break binary compatibility, while referencing `Interop.Threading` or `Interop.COM` from `Execution.Hosting` would violate package layering.
2. Pooled services pairing each worker session with an external `IDisposable` slot or directory lease (such as `WorkerSlotLease` from `Interop.Unmanaged`) had to maintain a manual `ConcurrentDictionary<TSession, TLease>(ReferenceEqualityComparer.Instance)` inside DI registration code, duplicating rollback-on-create-failure and `try/finally` disposal ordering.

## Decision

1. **Structured STA Pool Preset Options (`Execution.Hosting`):**
   - Add `ExecutionStaPoolOptions` containing `Name`, `WorkerCount`, `QueueCapacity`, `MaxOperationsPerSession`, and optional `MaxStackSize`, `DisposeTimeout`, `BeforeThreadStart`, `OnWorkerThreadStart`, and `CreateWorkerThreadScope`.
   - Add `ExecutionPoolConfiguration.ConfigureStaPool(ExecutionWorkerPoolOptions options, ExecutionStaPoolOptions preset)` delegating to the existing preset and applying any supplied non-null overrides, keeping `Execution.Hosting` decoupled from `Threading` and `COM` and leaving the existing 5-parameter overload unchanged.
2. **Leased Session Factory (`Execution`, `Execution.DependencyInjection`, `Execution.Hosting`):**
   - Add `LeasedExecutionSessionFactory<TSession, TLease> : ContextualExecutionSessionFactory<TSession>` (`where TSession : class`, `where TLease : class, IDisposable`) in `AdaskoTheBeAsT.Interop.Execution`.
   - `CreateSession` acquires `TLease`, passes it to `createSession`, tracks `(TSession -> TLease)` by reference identity, and disposes `TLease` if session creation throws or returns a duplicate reference.
   - `DisposeSession` detaches the lease, disposes `TSession` (via custom callback or `IDisposable`), and always disposes `TLease` in `finally`.
   - Add matching `AddExecutionWorker<TSession, TLease>` / `AddExecutionWorkerPool<TSession, TLease>` overloads in `Execution.DependencyInjection` and `AddExecutionWorkerHostedService<TSession, TLease>` / `AddExecutionWorkerPoolHostedService<TSession, TLease>` overloads in `Execution.Hosting`.

## Consequences

- Hosted STA interop pools configure stack size and lifecycle hooks declaratively in a single `ConfigureStaPool` call without introducing cross-package coupling.
- Per-session resource leases (worker slots, directory locks, apartment scopes) have first-class rollback and teardown guarantees without manual `ConcurrentDictionary` tracking in application startup code.
- Existing `ConfigureStaPool`, `DelegateExecutionSessionFactory<TSession>`, and DI/Hosting registration overloads remain fully source- and binary-compatible.
