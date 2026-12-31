# Changelog

Notable changes to `AdaskoTheBeAsT.Interop.Unmanaged`.
Historical release dates reflect tagged commit dates, not independently verified
NuGet publication dates.

See the [migration guide](MIGRATION.md) for upgrade steps.

## [6.0.0]

### Added

- **Cross-platform native library probing and atomic load-and-bind:**
  - `NativeLibraryPathResolver` and `NativeLibraryPathResolutionOptions` for cross-platform filename formatting, Linux musl detection, RID + fallback `runtimes/<rid>/native` probing, configured path/directory overrides, and extra probe directories.
  - `UnmanagedLibrary.LoadAndBind<TBinding>` overloads that dispose the loaded `UnmanagedLibrary` if the export-binding delegate throws.
- **Zero-allocation execution guard frame:**
  - `NativeExecutionFrame` (`ref struct`) and `NativeExecutionGuard.EnterFrame(...)` for stack-bound, zero-allocation floating-point and thread-error-mode hygiene, with `default` acting as an inactive no-op frame for conditional guarding.
- **Shared native memory contracts ([ADR 0011](adr/0011-shared-native-memory-and-callback-lifecycle-contracts.md)):**
  - `NativeUtf8View` (`readonly ref struct` whose `Equals`/`==`/`!=` distinguish `IsNull` from non-null empty buffers while `SequenceEqual` compares byte content only, with `FromNullTerminated`, `AsReadOnlySpan`, `ToStringUtf8`, `ToArray`, and `CopyTo`).
  - `NativeUtf8Input` (including `ValidateNoEmbeddedNull`), `NativeUtf8Callback<TResult>`, `NativeUtf8Action`, and `NativeUtf8Scope` (`net10.0+`) for scoped NUL-terminated UTF-8 encoding and bounded decoding.
  - `NativeMemoryValidation` explicit pointer, buffer length, and bounded NUL-termination guards.
  - `DependentSafeHandle` guaranteeing child-before-parent safe release ordering for `SafeHandle` and `IDisposable` parents.
  - Hardened `UnmanagedScratchBuffer` pointer leases (`UnmanagedScratchBufferLeaseState`) and `AllocateCopy` byte-copy helpers.
- **Reverse-interop callback lifecycle contracts ([ADR 0011](adr/0011-shared-native-memory-and-callback-lifecycle-contracts.md)):**
  - `NativeCallbackExceptionBoundary` for capturing managed exceptions before unwinding across native frames.
  - `NativeCallbackStateSlot<TState>` and `NativeCallbackStateScope<TState>` for `[ThreadStatic]` nested reentrant callback state.
  - `NativeCallbackToken`, `NativeCallbackTokenSlot<TState>`, `NativeCallbackTokenTable<TState>`, and `NativeCallbackLease<TState>` for generation-guarded `void*` user-data token registration and safe unregistration during in-flight callbacks.
  - `NativeCallbackShutdownCoordinator`, `NativeShutdownState`, `NativeShutdownResult`, `NativeCallbackActivityKind`, and `NativeCallbackActivityScope` for ordered drain/stop/destroy callback quiescence.
- **Instance-bound native API source generator and diagnostics ([ADR 0012](adr/0012-instance-bound-native-api-source-generator.md)):**
  - Public `[NativeApi]` (`NativeApiAttribute`) and `[NativeExport]` (`NativeExportAttribute`) attributes in `AdaskoTheBeAsT.Interop.Unmanaged`.
  - New standalone development-only Roslyn package `AdaskoTheBeAsT.Interop.Unmanaged.Generators` (`netstandard2.0`, `analyzers/dotnet/cs/`, zero runtime dependencies, zero deployed Roslyn assemblies) emitting cached `delegate* unmanaged[Cdecl|Stdcall]` fields on modern .NET, concrete `[UnmanagedFunctionPointer]` delegate fallback on `.NET Framework`, `Has<Method>` capability properties for optional exports, non-colliding constructors (`InitializeNativeExports`), and compile-time raw-ABI diagnostics `ATI0001`–`ATI0005`, `ATI0012`, and `ATI0015`–`ATI0019` (including PE metadata `TypeAttributes.LayoutMask` verification for external structs).
- **Process-global runtime ownership, rollback cleanup, pinned libraries, scoped string/BSTR helpers, and extended `[NativeApi]` generation ([ADR 0015](adr/0015-runtime-ownership-cleanup-pinned-libraries-and-extended-native-api-generation.md)):**
  - `NativeRuntimeOwnership` (`Acquire`, `TryAcquire`, `AcquireLease`, `IsOwnedBy`, `Release`, `Poison`) and `NativeRuntimeOwnershipLease` for single-owner process-global native runtimes with permanent poison semantics.
  - `NativeCleanup` (`Attempt`, `ThrowIfFailed`) for deterministic multi-step rollback and teardown exception aggregation without masking primary causes.
  - `ProcessPinnedLibrary<TBinding>` and `ProcessPinnedLibrary` for single-path, thread-safe, process-lifetime native library binding backed by `UnmanagedLibrary.LoadAndBind`.
  - `NativeUtf8Input.WriteNullTerminated(string, byte*, int)` and 2-string `NativeUtf8Input.InvokeWithNullTerminated` (`NativeUtf8PairCallback<TState, TResult>`, `NativeUtf8PairAction<TState>`); scoped `NativeByteString.InvokeWithNullTerminatedAscii`, `InvokeWithNullTerminatedLatin1`, and zero-allocation pinned `InvokeWithNullTerminatedUtf16`; and `ScopedBStr` (`FromManaged`, `Attach`, `ToManagedString`, `Detach`, `Dispose`).
  - Extended `[NativeApi]` / `[NativeExport]` attributes and `AdaskoTheBeAsT.Interop.Unmanaged.Generators` with blittable `ref`/`out`/`in`/`ref readonly` parameters, `SetLastError` capture on `[NativeApi]` and `[NativeExport]`, parameterless `[NativeExport]` defaulting to method name + `AlternateNames` fallback chains, and opt-in `[NativeUtf8]` (`NativeUtf8Attribute`) on by-value `string`/`string?` parameters.
- **Native fixture & validation coverage:**
  - Extended `test/native/unmanaged/` (`fixture.c` + `fixture_alt.c`) with ABI `sizeof`/`offsetof` probes, allocation-accounting failure-injection hooks, delayed native callback threads, and two-module optional-export probes verified on both x64 and real Win32 x86 processes.
  - Updated `samples/NativeSmoke` (Release, Trimmed, NativeAOT) and added `scripts/ci/Test-PackedGeneratorConsumer.ps1` to validate packed NuGet consumption and zero deployed Roslyn/generator assemblies.

## [5.1.0]

Adds per-slot generations to worker leases and required typed native export lookup.

## [5.0.0] - 2026-11-15

### Breaking changes

- Remove the out-of-support `net8.0` and `net9.0` package targets. Supported
  targets are now `net11.0`, `net10.0`, `net481`, `net48`, and `net472`.

### Added

- Add `net11.0` target framework support to `AdaskoTheBeAsT.Interop.Unmanaged`
  and unit tests alongside `net10.0`, `net481`, `net48`, and `net472`, with
  trimming and AOT analyzers enabled on `net11.0`.
- Add `UnmanagedLibrary.GetRequiredExport` (instance and static overloads) and
  Windows-only `UnmanagedLibrary.BaseAddress` / `GetBaseAddress(SafeLibraryHandle)`,
  `GetLoadedFilePath`, `ContainsAddress`, `TryGetLoadedModuleFromAddress`, and
  `GetRequiredSystemExport`.
- Add Windows `PeImageEditor` (`PeMachine`, `PeImageValidationOptions` including
  `ForExecutable`, `PeImportModuleRemoval`, `PeImportSymbolRewrite`,
  `PeVerifiedBytePatch`) for bounds-checked PE32/PE32+ export-name rewrites,
  witness-verified import-module descriptor removal, import and delay-load import
  rewrites, import-by-name symbol rewrites, verified RVA byte and ASCII/UTF-16/Delphi
  `ShortString` patches, `FileOffsetToRva`, `SetLargeAddressAware`, Authenticode
  clearing with PE checksum recalculation, and atomic idempotent `SaveIfChanged`
  staging.
- Add Windows `LoadedModuleMemory` and `LoadedModuleIdentity` for live mapped-PE
  identity verification (`Machine`, `TimeDateStamp`, `SizeOfImage`), runtime named
  and ordinal IAT redirection (`RedirectImportFunction`, `TryRedirectImportFunction`,
  `TryRedirectImportOrdinal`), scoped-`VirtualProtect` `WriteVerifiedBytesAtRva`
  (with `FlushInstructionCache` on executable sections), and writable-only
  `ClearWritableBytesAtRva` `.data`/`.bss` scratch resets.
- Add Windows `IsolatedLibrarySet` (`IsolatedLibrarySetOptions`,
  `IsolatedModuleSpecification`, `CompanionCopyMode`,
  `IsolatedCompanionFileSpecification`, `IsolatedCompanionDirectorySpecification`,
  `StaleDirectorySweepResult`) and `WorkerModuleNaming` for staging and loading
  independent per-worker copies of stateful native DLL dependency graphs and
  pre-`DllMain` companion files/directories (with `TransformBytes` and
  traversal/reparse/collision checks), path-length and ASCII path preflight guards,
  `PinModulesForProcessLifetime` lease-retaining support, namespace/generation
  scoping, reverse-topological unload, `.unmanaged-isolation.marker` and
  `.unmanaged-isolation.lease` directory ownership, optional owning-thread
  affinity, and `SweepStaleWorkerDirectories` crash cleanup.
- Add `WorkerSlotAllocator` and `WorkerSlotLease` for bounded `00..99` worker-slot
  leasing with excluded-slot reservations and per-instance thread-sticky slot
  preference.
- Add `NativeByteString` for fixed-width NUL-terminated ASCII/Latin-1, Fortran
  space-padded ASCII, and Delphi/Pascal `ShortString` byte-buffer marshaling, plus
  opt-in `buildTransitive/AdaskoTheBeAsT.Interop.Unmanaged.targets`
  (`EnableLargeAddressAwareAppHost`) to stamp `IMAGE_FILE_LARGE_ADDRESS_AWARE` on
  `win-x86` apphosts during build and publish.
- Add `PinnedLibraryCache` / `PinnedLibraryCache<TKey, THandles>` single-flight
  fault-evicting process-lifetime handle caches and `UnmanagedScratchBuffer`
  `SafeBuffer`-backed unmanaged scratch buffers with ref-counted `PointerLease`
  scopes.
- Add `NativeExecutionGuard`, `NativeExecutionScope`, and `NativeErrorMode` for
  thread-affine FPU/SSE exception masking and sticky-flag clearing (preserving
  caller rounding and x86 precision modes), per-thread Windows error-dialog
  suppression (`SetThreadErrorMode`), and explicit process-wide
  `SuppressProcessErrorDialogs`.
- Include `/test/native/` fixture sources and CMake build targets in
  `AdaskoTheBeAsT.Interop.Unmanaged.slnx`, extended with stateful multi-DLL
  (`isoleaf0`, `isochild`, delay-loaded `isodelay`, `isoparent`), import-compaction
  (`isocompact`, `isounused`), executable (`isohelper`), runtime IAT/memory/pre-`DllMain`
  (`isohook`, `isohookdep`), and x86/x64 FPU trap/rounding fixtures.

### Changed

- Update `global.json` to .NET SDK `11.0.100`, set `<LangVersion>` to `14.0`,
  and upgrade build analyzers (`AdaskoTheBeAsT.*` `*.300`, `Meziantou.Analyzer 3.0.341`,
  `Microsoft.CodeAnalysis.* 5.12.0`, `Microsoft.CodeAnalysis.NetAnalyzers 11.0.100`,
  `Microsoft.VisualStudio.Threading.Analyzers 18.12.1`, `Roslynator.* 5.0.1`,
  `SonarAnalyzer.CSharp 10.36.0.15337`, `StyleCop.Analyzers 1.3.180`) and
  unit-test packages (`Microsoft.NET.Test.Sdk 18.12.0`,
  `Microsoft.Testing.Extensions.GitHubActionsReport 2.5.3`, `AwesomeAssertions 9.6.0`,
  `xunit.v3 4.0.3`, `xunit.analyzers 2.3.0`).
- Align `test/Validate-Package.ps1`, `test/Verify-DeterministicBuild.ps1`,
  `samples/NativeSmoke`, `benchmarks/CallbackBenchmarks`, and documentation with
  the five `5.0.0` target frameworks (`net11.0`, `net10.0`, `net481`, `net48`,
  `net472`) and .NET SDK `11.0.100`.
- Add [ADR 0002](adr/0002-net11-upgrade-and-target-framework-lifecycle.md),
  [ADR 0003](adr/0003-verified-pe-image-editor.md),
  [ADR 0004](adr/0004-isolated-native-library-sets-and-directory-leases.md),
  [ADR 0005](adr/0005-native-execution-guards-and-export-ergonomics.md),
  [ADR 0006](adr/0006-pe-export-rewrites-import-compaction-and-string-patches.md),
  [ADR 0007](adr/0007-loaded-module-iat-redirection-and-provenance.md),
  [ADR 0008](adr/0008-companion-staging-path-guards-and-process-lifetime-pinning.md),
  and [ADR 0009](adr/0009-worker-slot-leasing-native-byte-strings-and-pinned-caches.md)
  documenting the `5.0.0` architecture decisions.

## [4.0.1] - 2026-10-25

### Fixed

- Cache `GetDelegateForFunctionPointer<T>` `DynamicMethod` thunks per delegate type and calling convention with a closed target and `typeof(object)` owner so `.NET Framework` `DynamicMethodDesc` recycling in Debug builds cannot reuse a stale `PInvokeCalliStub` across garbage collection cycles.
- Add `where TDelegate : class, Delegate` to `PinDelegate<TDelegate>` and `PinConcreteDelegate<TDelegate>`, reject abstract `Delegate` and `MulticastDelegate` type arguments in `PinConcreteDelegate<TDelegate>`, and call `Marshal.GetFunctionPointerForDelegate<TDelegate>(callback)`.
- Enable `ContinuousIntegrationBuild` and `Deterministic` when `GITHUB_ACTIONS` is `true` in `AdaskoTheBeAsT.Interop.Unmanaged.csproj`, and use `$(MSBuildThisFileDirectory)` for the SARIF `ErrorLog` path in `Directory.Build.targets`.
- Align `test/Validate-Package.ps1`, `test/Verify-DeterministicBuild.ps1`, and `test/Directory.Build.props` with the six supported `4.0.x` target frameworks (`net10.0`, `net9.0`, `net8.0`, `net481`, `net48`, `net472`), and retry transient file-lock errors during `NativeFixture.Dispose()` cleanup.

### Changed

- Update `global.json` to .NET SDK `10.0.402` and upgrade build analyzers (`StyleCop.Analyzers 1.3.151-beta`, `SonarAnalyzer.CSharp 10.35.0.4138`, `Meziantou.Analyzer 3.0.316`, `AdaskoTheBeAsT.CodeCracker.CSharp 1.1.0.270`, `Microsoft.CodeAnalysis.NetAnalyzers 10.0.402`, `Microsoft.VisualStudio.Threading.Analyzers 18.12.1`, `Roslynator.* 5.0.1`) and unit-test packages (`Microsoft.NET.Test.Sdk 18.11.0`, `Microsoft.Testing.Extensions.GitHubActionsReport 2.5.1`, `Moq 4.21.0`, `xunit.v3 4.0.2`, `xunit.analyzers 2.2.0`, `xunit.runner.visualstudio 4.0.1`).
- Preserve explicit `IntPtr` and `UIntPtr` types across interop declarations with `#pragma warning disable SA1121` and add targeted `CC0022` suppressions in disposal unit tests.
- Expand unit tests for `PinConcreteDelegate` abstract delegate validation and collectible `AssemblyLoadContext` callbacks using a collectible struct parameter.
- Add [ADR 0001](adr/0001-delegate-pin-constraints-and-analyzer-baseline.md) and update documentation and validation notes.

## [4.0.0]

Public callback lifetime scopes, stricter validation, and improved loader
diagnostics. See the [migration guide](MIGRATION.md#from-300-to-400) for changes
that require attention when upgrading from 3.0.0.

### Breaking changes

- Remove the `net462`, `net47`, and `net471` package targets. Remaining targets
  are `net10.0`, `net9.0`, `net8.0`, `net481`, `net48`, and `net472`.
- Reject embedded NUL characters in library and export names with
  `ArgumentException` before calling a native loader.
- Validate `GetDelegateForFunctionPointer<T>` as a raw, non-marshaling API.
  Unsupported signatures now fail before invocation. Rejected types include
  managed references, `bool`, `char`, `decimal`, nullable values, managed
  `ref`/`out` parameters or returns, and unsupported struct layouts.
  `[MarshalAs]` and `SetLastError` are also rejected.
- Require a concrete, closed delegate and restrict raw calling conventions to
  `Cdecl`, `StdCall`, and `Winapi`.
- Add dynamic-code and trimming annotations to reflection/emission-based public
  APIs on modern targets. Consumers treating analyzer warnings as errors may need
  to change call sites.

### Added

- Public `PinDelegate` and `PinConcreteDelegate` factories for `DelegatePin`
  callback lifetime scopes. `PinConcreteDelegate` avoids proxy emission and
  rejects generic callback types.
- Explicit dynamic-code guards with guidance toward no-emission alternatives.
- Controlled native fixtures, callback lifecycle and collectible-context tests,
  trimmed/NativeAOT consumer samples, callback benchmarks, and package and
  deterministic-build validation scripts.
- A migration guide and this changelog.

### Fixed

- Adapt the default Windows search flags for bare module names by omitting
  `LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR` while retaining System32-only search.
  Fully qualified paths retain the original defaults.
- Include the system error description in Windows load failures while preserving
  the native error code.
- Preserve the original loader exception on modern non-Windows load failures,
  set the wrapper's native error code to zero, and preserve the ambient last error.
- Generate generic callback proxies from the callback's runtime type, including
  when it is passed through a base `Delegate` reference.
- Preserve full multicast invocation behavior and parameter/return marshaling
  metadata in callback proxies.
- Cache proxies safely for concurrent creation. Use weak-key caching and
  collectible generated assemblies on modern .NET so released proxies do not
  permanently root collectible plugin contexts. Legacy generated assemblies
  remain non-collectible.

### Changed

- Use .NET SDK `10.0.401`, xUnit v3, and Microsoft.Testing.Platform for repository
  tests; update test and analyzer dependencies.
- Clarify module ownership, callback shutdown, platform validation limits, raw
  ABI restrictions, and trimming/NativeAOT boundaries in the README.

## [3.0.0] - 2026-04-20

### Breaking changes

- Replace the `netstandard2.0` target with explicit .NET Framework targets:
  `net462`, `net47`, `net471`, `net472`, `net48`, and `net481`.
  Keep `net8.0`, `net9.0`, and `net10.0`.

### Added

- Cross-platform loading and export lookup: `NativeLibrary` on modern
  non-Windows .NET and a legacy Mono `dlopen`/`dlsym` fallback for Linux/macOS.
- Instance and static `TryGetExport` methods for raw export addresses.
- Platform-aware safe-handle release and explicit handle references during
  export lookup.

### Fixed

- Copy `[UnmanagedFunctionPointer]` calling convention and attribute fields to
  generated generic callback proxies.

### Changed

- Expand cross-platform API documentation, tests, CI, and repository tooling.

## [2.0.0] - 2026-04-07

### Changed

- Centralize library loading and typed export lookup.
- Add explicit argument checks for typed export lookup, null callbacks, zero raw
  pointers, and non-delegate type arguments.
- Expand XML documentation and README guidance for loading flags, callback roots,
  module ownership, and marshaling.
- Update dependencies. Retain `netstandard2.0`, `net8.0`, `net9.0`, and `net10.0`.

## [1.0.0] - 2025-11-23

### Added

- First tagged release with Windows native library loading, `LoadLibraryFlags`,
  `SafeLibraryHandle` ownership, and instance/static typed export lookup.
- Managed callback pointers with keep-alive binders, generic callback proxy
  support, and an IL-emitted raw function-pointer-to-delegate helper.
- Unit tests, XML documentation, and package metadata.
- Targets for `netstandard2.0`, `net8.0`, `net9.0`, and `net10.0`.

[5.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/compare/v4.0.1...v5.0.0
[4.0.1]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/compare/v4.0.0...v4.0.1
[4.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/compare/v3.0.0...v4.0.0
[3.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/compare/v2.0.0...v3.0.0
[2.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Interop.Unmanaged/tree/v1.0.0
