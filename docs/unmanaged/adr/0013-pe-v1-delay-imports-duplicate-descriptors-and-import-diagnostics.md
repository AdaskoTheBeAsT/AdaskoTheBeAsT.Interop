# 0013. PE v1 delay-import descriptors, duplicate import descriptors, symbol collapse, and unresolved-import diagnostics

**Status:** Accepted in 6.0.0

## Context

`PeImageEditor` (ADR-0003, ADR-0006) was initially designed around strict modern PE assumptions:

1. `ParseDelayImportDescriptors()` rejected any `IMAGE_DELAYLOAD_DESCRIPTOR` whose `grAttrs` lacked the v2 `dlattrRva` (`0x1`) bit. Legacy x86 Borland C++Builder and Visual C++ 6.0 DLLs (such as vendor catalog binaries) emit valid PE32 v1 delay-import descriptors (`grAttrs == 0`) where `szName`, `pIAT`, `pINT`, and non-ordinal `pINT` thunk entries are absolute virtual addresses (`ImageBase + RVA`). Rejecting them prevented `PeImageEditor` and `IsolatedLibrarySet` from loading or isolating those DLLs even when delay imports were not being rewritten.
2. `RewriteImportSymbol` and `RewriteImportModuleName` rejected any PE containing duplicate `IMAGE_IMPORT_DESCRIPTOR` entries for the same module or any rewrite whose target symbol/module already existed in the import table. Borland Delphi 7 linkers emit multiple per-unit descriptors for `kernel32.dll` / `gdi32.dll` / `oleaut32.dll`, and Windows Nano Server compatibility patching routinely collapses multiple unused GUI/INI imports (for example `StrCpyW` / `StrCatW` -> `StrCmpW` or unused `gdi32.dll` calls -> `GdiFlush`) or merges `olepro32.dll` into an existing `oleaut32.dll` import table. Consumers had to fall back to raw RVA byte patches, losing import-table structural validation and hint/bound-import reconciliation.
3. Callers diagnosing missing DLLs or exports on minimal Windows hosts (such as Nano Server) had to re-implement `PEReader` RVA-to-offset mapping and Win32 `LoadLibraryExW` / `GetProcAddress` loops outside the library.

## Decision

Extend `AdaskoTheBeAsT.Interop.Unmanaged` while keeping all existing strict fail-closed defaults unchanged:

1. **PE Optional Header `ImageBase` & v1 Delay-Import Descriptors:**
   - Parse `ImageBase` into `PeHeaderInfo` (`uint32` at optional-header offset `28` for PE32, `uint64` at offset `24` for PE32+) and cross-validate it against `PEReader` on `net8.0+`.
   - Extend `PeImageEditor.ParseDelayImportDescriptors()` to accept PE32 v1 descriptors (`grAttrs == 0`) by translating non-zero VAs (`dllName`, `iat`, `int`, and non-ordinal INT thunks) to RVAs via `va - ImageBase` with overflow and `SizeOfImage` bounds verification. Unknown attribute bits and v1 descriptors in PE32+ images continue to fail closed with `BadImageFormatException`.
2. **Opt-In Duplicate Descriptor & Target-Collapse Rewrites:**
   - Extend `PeImportSymbolRewrite` with opt-in init properties defaulting to strict behavior:
     - `AllowDuplicateModuleDescriptors` (default `false`),
     - `AllowDuplicateTargetSymbol` (default `false`),
     - `ExpectedHint` (`ushort?`, default `null`) to verify the original `IMAGE_IMPORT_BY_NAME.Hint` before zeroing it.
   - Add `PeImportModuleRewrite` with `AllowDuplicateModuleDescriptors` and `AllowExistingTargetModule` (both default `false`), plus `PeImageEditor.RewriteImportModuleName(PeImportModuleRewrite)`, `PeImageEditor.RewriteDelayImportModuleName(PeImportModuleRewrite)`, and `IsolatedModuleSpecification.ImportModuleRewrites`.
   - Preserve idempotence when re-opening an already-patched image, including when multiple symbols collapse onto the same target symbol with zeroed hints.
3. **Structured PE Import Inspection & Windows Unresolved-Import Diagnostics:**
   - Add cross-platform `PeImportedSymbol` and `PeImageEditor.GetImportedSymbols()` / `GetDelayImportedSymbols()`.
   - Add Windows-only `PeImportDiagnostics.FindUnresolvedImports(...)` with `PeImportDiagnosticOptions`, `PeUnresolvedImport`, and `PeUnresolvedImportKind` (`MissingModule`, `MissingSymbol`, `MissingOrdinal`), probing both named and ordinal imports while deterministically releasing temporary `SafeLibraryHandle` instances.

## Consequences

- Existing callers of `PeImageEditor.RewriteImportModuleName(string, string)` and `PeImportSymbolRewrite` keep identical strict ambiguity rejection unless they explicitly opt in.
- Borland C++Builder PE32 DLLs with v1 delay-import descriptors can be inspected, patched, and isolated via `IsolatedLibrarySet` without bespoke staging code.
- Delphi duplicate-descriptor and Nano Server import-collapse patches remain declarative, structurally verified, and idempotent without raw `.idata` byte-offset workarounds.
- `AdaskoTheBeAsT.Interop.Unmanaged` keeps zero NuGet dependencies and full trimming/NativeAOT compatibility.
