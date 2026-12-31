# Architecture Decision Records

This folder contains the Architecture Decision Records (ADRs) for `AdaskoTheBeAsT.Interop.COM`.

An ADR captures a single architecturally significant decision, the context in which it was made, the forces considered, and its consequences. We use a lightweight [MADR](https://adr.github.io/madr/)-inspired format.

## Index

| ID | Title | Status | Introduced in |
| -- | ----- | ------ | ------------- |
| [0001](0001-record-architecture-decisions.md) | Record Architecture Decisions | Accepted | v3.0.0 |
| [0002](0002-registration-free-com-via-activation-contexts.md) | Use Registration-Free COM via Activation Contexts | Accepted | v1.0.0 |
| [0003](0003-result-pattern-instead-of-exceptions.md) | Expose a Result Pattern Instead of Throwing from the Public API | Accepted | v1.0.0 |
| [0004](0004-static-executor-api.md) | Expose Functionality Through a Static `Executor` Class | Accepted | v1.0.0 |
| [0005](0005-internal-native-methods-wrapper.md) | Encapsulate Win32 P/Invoke in an Internal `NativeMethods` | Accepted | v1.0.0 |
| [0006](0006-strict-analyzer-stack.md) | Enforce a Strict Analyzer Stack with Warnings as Errors | Accepted | v1.0.0 |
| [0007](0007-multi-target-frameworks.md) | Multi-Target `netstandard2.0`, Modern .NET, and .NET Framework | Superseded by ADR-0021 | v2.0.0 / v3.0.0 |
| [0008](0008-libraryimport-on-net8-plus.md) | Use `LibraryImport` Source Generator on .NET 8+ | Accepted | v2.0.0 |
| [0009](0009-com-path-descriptor.md) | Introduce `ComPathDescriptor` for Multi-Context Activation | Accepted | v2.0.0 |
| [0010](0010-com-object-handle-lifetime-api.md) | Introduce `ComObjectHandle<T>` Lifetime API with Explicit Free | Accepted | v2.1.0 |
| [0011](0011-pump-sta-messages-after-com-calls.md) | Pump Pending STA Windows Messages Around COM Calls | Superseded by ADR-0019 | v2.1.0 |
| [0012](0012-com-object-handle-idisposable.md) | Make `ComObjectHandle<T>` Implement `IDisposable` | Accepted | v3.0.0 |
| [0013](0013-icomexecutor-abstraction.md) | Introduce `IComExecutor` Abstraction and `ComExecutor` Implementation | Accepted | v3.0.0 |
| [0014](0014-supported-os-platform-windows.md) | Annotate Public Surface with `[SupportedOSPlatform("windows")]` | Accepted | v3.0.0 |
| [0015](0015-ci-reusable-workflow.md) | Adopt a Shared Reusable GitHub Actions CI Workflow | Accepted | v3.0.0 |
| [0016](0016-remove-x86-platform-target.md) | Build the Managed Library as `AnyCPU` | Accepted | v3.0.0 |
| [0017](0017-no-dependency-injection-package.md) | Do Not Ship a Separate `DependencyInjection` Package (For Now) | Accepted | v3.0.0 |
| [0018](0018-eventsource-for-leaked-handles.md) | Diagnostic `EventSource` for Leaked `ComObjectHandle<T>` | Accepted | v3.0.0 |
| [0019](0019-safe-activation-context-cleanup.md) | Enforce Activation-Context Lifetime and Bound Message Pumping | Accepted | v4.0.0 |
| [0020](0020-host-owned-message-pumping.md) | Support Host-Owned Message Pumping and Explicit RCW Ownership | Accepted | v4.0.0 |
| [0021](0021-consolidate-supported-target-frameworks.md) | Consolidate Supported Target Frameworks to Modern .NET and Supported .NET Framework | Superseded by ADR-0025 | v4.0.0 |
| [0022](0022-explicit-intptr-and-analyzer-hygiene.md) | Preserve Explicit `IntPtr`/`UIntPtr` Win32 Signatures and Isolate Multi-Architecture Solution Builds | Accepted | v4.0.1 |
| [0023](0023-nanoserver-inproc-class-factory-fallback.md) | Fall Back to Manifest-Driven In-Process Class Registration on Windows Nano Server | Accepted | v4.1.0 |
| [0024](0024-nanoserver-sta-shim-and-options.md) | Provide an In-Process User-Mode STA & Win32 Message-Queue Shim and `NanoServerOptions` Toggles on Windows Nano Server | Accepted | v4.2.0 |
| [0025](0025-update-target-frameworks-to-net11-net10-and-netframework.md) | Update Supported Target Frameworks to .NET 11, .NET 10, and Supported .NET Framework | Accepted | v5.0.0 |
| [0026](0026-activation-scopes-and-derived-icomactivationexecutor.md) | Introduce Persistent Multi-Coclass Activation Scopes via `IComActivationScope` and Derived `IComActivationExecutor` | Accepted | v5.0.0 |
| [0027](0027-reference-counted-module-leases-and-apartment-aware-fallback.md) | Reference-Counted Native Module Leases, `DllCanUnloadNow` Unload Safety, and Apartment-Aware Fallback Initialization | Accepted | v5.0.0 |
| [0028](0028-manifest-normalization-proxy-stub-handling-and-hkcu-leases.md) | Pre-Activation Manifest Normalization, Declared Proxy/Stub Differentiation, and Reference-Counted `HKCU` Registry Leases | Accepted | v5.0.0 |
| [0029](0029-vtable-module-isolation-diagnostics.md) | Vtable-to-`HMODULE` Worker Isolation Diagnostics (`ComModuleDiagnostics`) | Accepted | v5.0.0 |
| [0030](0030-safearray-marshal-for-vb6-and-delphi-interop.md) | Ownership-Aware `SafeArrayMarshal` Utilities for VB6 1-Based and Delphi Untyped `SAFEARRAY*` Payloads | Accepted | v5.0.0 |
| [0031](0031-wx-enforcement-legacy-ole2-dispenser-manager-and-startup-prep.md) | Enforce Strict W^X Memory Protection, Opt-In Legacy OLE2 & `CLSID_DispenserManager` Fallbacks, and Startup Preparation on Nano Server | Accepted | v5.0.0 |
| [0032](0032-force-inproc-fallback-and-apartment-class-factory-refcounting.md) | Explicit WinSxS Bypass (`ForceInProcessFallback`) and Apartment-Scoped Class-Factory Reference Counting | Accepted | v5.0.0 |
| [0033](0033-direct-hmodule-class-factory-instantiation.md) | Direct `HMODULE` Class-Factory Instantiation via `ComClassFactory` and Activation-Scope Helpers | Accepted | v5.0.0 |
| [0034](0034-thread-ierrorinfo-diagnostics-and-vb6-hresult-unpacking.md) | Thread `IErrorInfo` Diagnostics and VB6 / `FACILITY_ITF` `HRESULT` Unpacking | Accepted | v5.0.0 |
| [0035](0035-bidirectional-progid-leases-and-hkcu-short-circuiting.md) | Bidirectional `ProgID` / `VersionIndependentProgID` Registry Leases and `HKCR`-Presence Short-Circuiting | Accepted | v5.0.0 |
| [0036](0036-coreclr-sta-prewarming-and-per-module-couninitialize-guard.md) | CoreCLR STA `OleMainThreadWndClass` Pre-Warming and Opt-In Per-Module Unbalanced `CoUninitialize` IAT Guard | Accepted | v5.0.0 |
| [0037](0037-thread-affine-automation-locale-scope.md) | Thread-Affine Win32 Automation `LCID` and Managed Culture Scope (`ComAutomationLocaleScope`) | Accepted | v5.0.0 |
| [0038](0038-rcw-free-inproc-server-probing-and-worker-manifest-rewriting.md) | RCW-Free In-Proc Server Provenance Probing and Validated Worker SxS Manifest Rewriting | Accepted | v5.0.0 |
| [0039](0039-scoped-com-instances.md) | Shared COM Instance Lifetimes | Accepted | v5.1.0 |
| [0040](0040-nano-server-data-access-compatibility.md) | Opt-In Nano Server Data Access Setup | Accepted | v5.1.0 |
| [0041](0041-nano-host-detection-safe-release-sta-runtime-lease-and-com-quirks.md) | Nano Server Host Detection, Safe COM Release, STA Runtime Lease, and COM Module Memory Quirks | Accepted | v6.0.0 |

## Conventions

- Each file is named `NNNN-kebab-case-title.md`, where `NNNN` is a zero-padded monotonically increasing number.
- Never rewrite an accepted ADR's decision once merged. If a later decision invalidates it, mark the original as `Superseded by ADR-NNNN` and create a new record.
- Keep each ADR short (ideally one or two pages). Link to code, commits, or issues rather than duplicating content.

## Template

See [`template.md`](template.md) for the skeleton used by all ADRs in this repository.
