# 0012. Instance-bound native API source generator and raw-ABI diagnostics

**Status:** Accepted in 6.0.0

## Context

Handwriting cached `delegate* unmanaged[...]` or `[UnmanagedFunctionPointer]` binding tables over `UnmanagedLibrary` instances is repetitive and fragile. At the same time, binding via static `[DllImport]` / `[LibraryImport]` cannot target multiple independent `UnmanagedLibrary` instances simultaneously, and runtime reflection or dynamic IL emission breaks trimming and NativeAOT.

Shipping a Roslyn source generator directly inside the runtime NuGet package (`AdaskoTheBeAsT.Interop.Unmanaged`) would couple runtime upgrades to analyzer versioning and risk leaking build-time tooling considerations into consumers that do not use source generation.

## Decision

Split the feature across two coordinated packages in the `Unmanaged` family:

1. **Public attributes in `AdaskoTheBeAsT.Interop.Unmanaged`:**
   - `NativeApiAttribute` (applied to top-level `sealed partial class` declarations, optionally specifying a default `CallingConvention.Cdecl` or `CallingConvention.StdCall`).
   - `NativeExportAttribute` (applied to defining instance `partial` methods with explicit export symbol name, optional `Optional = true`, and optional per-method `CallingConvention`).
2. **Standalone development-only Roslyn package `AdaskoTheBeAsT.Interop.Unmanaged.Generators`:**
   - Targets `netstandard2.0` against `Microsoft.CodeAnalysis.CSharp` `4.8.0` for broad SDK compatibility, packs strictly under `analyzers/dotnet/cs/`, sets `DevelopmentDependency=true`, `IncludeBuildOutput=false`, and `SuppressDependenciesWhenPacking=true` (zero NuGet dependencies, zero bundled Roslyn DLLs).
   - Uses `IIncrementalGenerator` with `ForAttributeWithMetadataName` and purely equatable value models (`EquatableArray<T>`, `LocationInfo`, `DiagnosticInfo`) so unaffected types remain cached across edits.
   - Emits deterministic LF-normalized source files per `[NativeApi]` type:
     - On modern .NET (where `CallConvCdecl`/`CallConvStdcall` metadata exists), emits cached `delegate* unmanaged[Cdecl|Stdcall]` fields, `GetRequiredExport` / `TryGetExport` binding, `Has<Method>` capability properties for optional exports, descriptive `EntryPointNotFoundException` before invocation when missing, a non-colliding `UnmanagedLibrary` constructor (or private `InitializeNativeExports(UnmanagedLibrary)` when the user declares a colliding constructor), and `GC.KeepAlive(this.__library)`.
     - On `.NET Framework`, emits concrete `[UnmanagedFunctionPointer]` delegate types bound via `Marshal.GetDelegateForFunctionPointer<TDelegate>` so the same declarations compile and run across all five repository TFMs (`net11.0`, `net10.0`, `net481`, `net48`, `net472`).
   - Validates raw ABI types and reports compile-time error diagnostics (`ATI0001`–`ATI0005`, `ATI0012`, `ATI0015`–`ATI0019`), including inspecting PE `TypeAttributes.LayoutMask` via `System.Reflection.Metadata` for external metadata structs whose `[StructLayout]` pseudo-custom attribute is not exposed by `ISymbol.GetAttributes()`.

## Consequences

- `AdaskoTheBeAsT.Interop.Unmanaged` keeps zero NuGet dependencies and full trimming/NativeAOT compatibility for generated bindings.
- Applications consuming `AdaskoTheBeAsT.Interop.Unmanaged.Generators` deploy zero `Microsoft.CodeAnalysis*` and zero generator assemblies into `bin/` or `publish/`.
- Unified repository `v*` releases publish an explicit 8-package allowlist verified by `scripts/ci/Verify-ReleasePackages.ps1` and `scripts/ci/Test-PackedGeneratorConsumer.ps1`.
- Version one targets process-lifetime `UnmanagedLibrary` owners with fixed-arity raw-ABI signatures; automatic marshalling, `bool`, `char`, managed references, and `LayoutKind.Auto` structs are rejected at compile time.
