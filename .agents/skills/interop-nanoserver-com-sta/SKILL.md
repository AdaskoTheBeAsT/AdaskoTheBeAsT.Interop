---
name: interop-nanoserver-com-sta
description: Configure and troubleshoot registration-free COM (AdaskoTheBeAsT.Interop.COM), dedicated STA worker pools (Execution/Execution.Hosting/Threading), and isolated native DLLs (Unmanaged) on Windows Nano Server 2025 (ltsc2025) and adaskothebeast/nanoserver containers (x64 and x86). Use when containerizing Windows COM/STA workloads or diagnosing CreateActCtx ERROR_INVALID_FUNCTION, STA E_NOTIMPL, missing forwarders, or legacy OLE2/MDAC/Jet failures on Nano Server.
user-invocable: true
disable-model-invocation: false
license: MIT
---

# Windows Nano Server 2025: Registration-Free COM, STA & Native Interop

## Goal

Wire `AdaskoTheBeAsT.Interop.COM`, `AdaskoTheBeAsT.Interop.Threading`, `AdaskoTheBeAsT.Interop.Execution` (`Execution.Hosting`), and `AdaskoTheBeAsT.Interop.Unmanaged` cleanly so legacy COM and native Windows workloads run identically on Desktop Windows, Windows Server Core, stock `mcr.microsoft.com/windows/nanoserver:ltsc2025`, and `adaskothebeast/nanoserver` (x64 and x86) without `regsvr32`.

## Supporting references (read when needed)

- `references/nanoserver-troubleshooting.md` — `NanoServerOptions` property & environment-variable matrix, OS-shim vs. in-process W^X shim decision rules, Dockerfile checklist (x64 & x86), and exact error-code troubleshooting table.

## Architecture model

1. **Why Nano Server breaks default Windows COM/STA:**
   - `sxs.dll` is omitted (`ext-ms-win-kernel32-sidebyside-l1-1-0` has 0 targets) -> `CreateActCtxW` returns `ERROR_INVALID_FUNCTION (1)`.
   - `win32u.dll` is omitted -> unshimmed `CoInitializeEx(STA)` returns `E_NOTIMPL (0x80004001)`.
   - Legacy forwarder stubs (`kernel32.dll`, `user32.dll`, `advapi32.dll`, `ole32.dll`) reside in `System32\forwarders` (x64) / `SysWOW64\forwarders` (x86).
2. **How `AdaskoTheBeAsT.Interop.COM` adapts automatically:**
   - Detects Nano Server (`NanoServerOptions.IsNanoServerHost`), appends `forwarders` to `PATH`, and switches manifest activation to `DllGetClassObject` + apartment-scoped `combase!CoRegisterClassObject` / `CoRevokeClassObject`.
   - On **`adaskothebeast/nanoserver`** (recommended for production): automatically detects native OS-level `nanoserver_sta_shim.dll` (`NanoServerStaShim_GetCapabilities`) and defers STA/window/OLE2 capabilities to it.
   - On **stock Microsoft Nano Server**: automatically activates its strict-W^X in-process `NanoServerStaShim` + `NanoServerWindowManager` (zero `PAGE_EXECUTE_READWRITE`).

## Workflow

### 1. Process startup (before any STA thread starts)
Call `NanoServerOptions.PrepareProcess(...)` once on the startup thread before constructing any STA scheduler or `ExecutionWorkerPool`:

```csharp
if (OperatingSystem.IsWindows())
{
    NanoServerOptions.PrepareProcess(
        enableLegacyOle2Shim: needsLegacyOle2,
        enableDispenserManagerFallback: needsMdacOrJet);

    // Only when explicitly hosting private x86 legacy MDAC / Jet 4.0 data-access providers on Nano Server:
    if (NanoServerOptions.IsNanoServerHost && NanoServerDataAccessCompatibility.IsAvailable())
    {
        NanoServerDataAccessCompatibility.EnsureJet40AndDataAccessSeeded(sharedComDirectory);
    }
}
```

### 2. Wire the STA worker pool (`Execution.Hosting` + `Threading`)
Use `ExecutionPoolConfiguration.ConfigureStaPool` with `ExecutionStaPoolOptions` and `StaWorkerHooks` (which are platform-safe no-ops off Windows):

```csharp
ExecutionPoolConfiguration.ConfigureStaPool(
    options,
    new ExecutionStaPoolOptions
    {
        Name = "ComWorkerPool",
        WorkerCount = workerCount,
        QueueCapacity = queueCapacity,
        MaxOperationsPerSession = 500,
        MaxStackSize = 4 * 1024 * 1024, // Increase when hosting deep Delphi/VB6/Fortran stacks
        RejectReentrantCalls = true,
        BeforeThreadStart = static () =>
        {
            if (OperatingSystem.IsWindows())
            {
                NanoServerOptions.PrepareProcess();
            }
        },
        OnWorkerThreadStart = StaWorkerHooks.VerifyNativeStaOnWindows,
        CreateWorkerThreadScope = StaWorkerHooks.EnterOleStaScopeOnWindows,
    });
```

### 3. Activate COM per worker session (choose one clean ownership model)
- **Model A — `ComStaRuntimeLease` (session owns STA/OLE count + manifest activation + tracked RCWs):**
  1. Rewrite staged per-worker manifests with `ComManifestRewriter.FromFile(...).WithAssemblyIdentityName(...).RenameFile(...).StripDescriptions().SaveIfChanged(workerManifestPath)`.
  2. Activate with `ComActivationOptions { ForceInProcessFallback = true, PreloadModules = true, UnloadModulesOnDeactivate = true, PumpPendingMessages = false }`.
  3. Call `var comLease = ComStaRuntimeLease.Activate(dllPath, manifestPath, options, initializeOle: true);` and create instances via `comLease.ActivationScope.CreateInstance<TInterface>(clsid)` so `comLease.Dispose()` deterministically releases RCWs, revokes factories, unloads modules, and balances STA/OLE teardown.
- **Model B — `ScopedComInstance<T>` (lazy per-call or retained instance when the worker thread already owns STA via `StaWorkerHooks.EnterOleStaScopeOnWindows`):**
  - Pass `activate: () => { var r = executor.Activate(...); return r.Success ? r.Value! : throw r.Exception!; }` and `create: scope => ...`.
  - **Never** return `comLease.ActivationScope` from `ScopedComInstance`'s `activate` callback — both types dispose the `IComActivationScope` they own!

### 4. Guard every COM/native call inside the worker
1. Enforce thread affinity via `ThreadAffinity.Capture()` / `ThrowIfWrongThread(...)`.
2. Wrap calls in `using (NativeExecutionGuard.EnterFrame())` (FPU + Win32 error mode) and `using (ComAutomationLocaleScope.Enter())` (`0x0409` `en-US` for VB6/OLEAUT32/Delphi decimal parsing).
3. Translate failing `HRESULT`s via `ComErrorDiagnostics.CreateExceptionForHr(hr)` (captures `IErrorInfo` and unpacks VB6 `0x800Axxxx` / `FACILITY_ITF` codes).
4. Use `ComRuntime.FinalRelease(obj)` for safe deterministic RCW release, `ComModuleDiagnostics` for vtable module-isolation verification, and `ComModuleQuirks` for legacy unbalanced `CoUninitialize` / static `IUnknown*` slot cleanup / VB6 `Declare` cache redirection.

### 5. Container & x86 setup
- Ensure `C:\Windows\System32\forwarders` (x64) or `C:\Windows\SysWOW64\forwarders` (x86) is on container `PATH`, and copy matching x86/x64 VC++ runtime DLLs.
- For `win-x86` hosts needing 4 GiB VA space, add `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` to the `.csproj`.
- If running a 32-bit `.exe` apphost directly, set `DOTNET_ROOT` and `DOTNET_ROOT_X86` to the 32-bit .NET root (`C:\Program Files (x86)\dotnet`).
- Never use `regsvr32` in the Dockerfile.

## Guardrails

- Always pass **synchronous delegates** to STA schedulers, `ExecutionWorker`, and `MutexHelper` (an `async` delegate breaks STA apartment affinity across `await`).
- Never probe `win32u.dll` directly; use `NanoServerOptions.IsNanoServerHost`.
- Never disable both `ADASKO_NANOSERVER_DISABLE_STA_SHIM` and `NANOSERVER_DISABLE_STA_SHIM` unless intentionally reproducing unshimmed `E_NOTIMPL` behavior in tests.
- Keep `IsolatedLibrarySet` root directories short and ASCII (`C:\w`, `RequireAsciiWorkerPaths = true`, `MaxWorkerFilePathLength = 240`) when legacy COM/native DLLs use fixed `MAX_PATH` buffers.
