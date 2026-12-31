# Reference: Nano Server Options, Container Checklist & Troubleshooting

## 1. `NanoServerOptions` & Environment Variables

| Env Var | Runtime Member (`NanoServerOptions`) | Default | Notes |
| --- | --- | --- | --- |
| `ADASKO_NANOSERVER_DISABLE_SXS_FALLBACK=1` | `EnableSxsFallback` | `true` | Manifest `DllGetClassObject` + `CoRegisterClassObject` fallback when `CreateActCtxW` fails (`1`, `50`, `120`). |
| `ADASKO_NANOSERVER_DISABLE_STA_SHIM=1` | `EnableStaShim` | `true` | Built-in strict-W^X in-process STA & Win32 message-queue shim (`NanoServerStaShim`). |
| `NANOSERVER_DISABLE_STA_SHIM=1` | `ForceInProcessStaShim` / `RefreshStaState()` | `false` | Controls OS-level `nanoserver_sta_shim.dll` in `adaskothebeast/nanoserver`. |
| `ADASKO_NANOSERVER_ENABLE_LEGACY_OLE2_SHIM=1` | `EnableLegacyOle2Shim` | `false` | Opt-in W^X IAT shim for `OleRun`, `OleSaveToStream`, `OleLoadFromStream`, `CoInitialize`, `OleInitialize`, `OleUninitialize`. |
| `ADASKO_NANOSERVER_ENABLE_DISPENSER_MANAGER_FALLBACK=1` | `EnableDispenserManagerFallback` | `false` | Opt-in static pure-native W^X `CLSID_DispenserManager` provider for MDAC/OLE DB/Jet 4.0. |
| — | `IsNanoServerHost` | *(detected)* | `true` when `win32u.dll` is absent (Windows Nano Server). |
| — | `IsInProcessStaShimActive`, `IsLegacyOle2ShimActive`, `IsDispenserManagerFallbackActive` | *(detected)* | Diagnostic inspection of active W^X shims. |
| — | `PrepareProcess()` / `PrepareProcess(bool enableLegacyOle2Shim, bool enableDispenserManagerFallback = false)` | *(idempotent)* | Monotonic startup initializer; call before spawning STA worker pools. |
| — | `EnsureCurrentStaThreadInitialized()` | *(idempotent)* | Pre-warms CoreCLR lazy `OleMainThreadWndClass`; auto-invoked by `Executor` and `ComStaRuntimeLease`. |

## 2. OS Shim vs. In-Process Shim

- **Production best practice:** Run `AdaskoTheBeAsT.Interop.COM` on `adaskothebeast/nanoserver` (`nanoserver_sta_shim.dll` runs in native C++ before CLR starts, enabling `[STAThread]` on `Main()` with zero reverse-P/Invoke overhead, while `Interop.COM` handles registration-free `.manifest` activation).
- **Stock Microsoft Nano Server (`mcr.microsoft.com/windows/nanoserver:ltsc2025`):** Works out of the box with zero OS modifications via `AdaskoTheBeAsT.Interop.COM`'s W^X in-process STA shim; call `NanoServerOptions.PrepareProcess()` at startup before creating STA threads.

## 3. Troubleshooting Matrix

| Symptom / Code | Cause | Resolution |
| --- | --- | --- |
| `ERROR_INVALID_FUNCTION (1)` on `CreateActCtxW` | SxS fallback disabled on Nano Server. | Keep `NanoServerOptions.EnableSxsFallback = true` or set `ComActivationOptions.ForceInProcessFallback = true`. |
| `0x80004001` (`E_NOTIMPL`) on `STA` / `CoInitializeEx` | Both OS shim and in-process shim disabled, or STA thread started before `Interop.COM` initialized. | Call `NanoServerOptions.PrepareProcess()` at startup; verify `ADASKO_NANOSERVER_DISABLE_STA_SHIM` is unset. |
| `ERROR_MOD_NOT_FOUND (126)` | Missing `System32\forwarders` (`SysWOW64\forwarders` on x86) on `PATH`, or missing VC++/compiler runtime DLLs. | Add `forwarders` to `PATH`; bundle matching x86/x64 `vcruntime140.dll`, `msvcp140.dll`, and sibling dependencies next to the COM/native DLL. |
| `0x80010106` (`RPC_E_CHANGED_MODE`) | Thread already initialized in MTA when STA is required (or vice versa). | Run STA COM components inside an `ExecutionWorkerPool` (`UseStaThread = true`) or `SingleThreadedApartmentTaskScheduler`. |
| Startup deadlock/race on concurrent STA workers | Lazy CoreCLR STA threads racing on `OleMainThreadWndClass` under managed locks. | Call `NanoServerOptions.PrepareProcess()` on startup and wire `StaWorkerHooks.EnterOleStaScopeOnWindows` + `ComStaRuntimeLease.Activate(...)`. |
| `0x80040111` (`CLASS_E_CLASSNOTAVAILABLE`) for MDAC/Jet 4.0 | Missing `CLSID_DispenserManager` or private x86 data-access registry entries. | Enable `PrepareProcess(enableLegacyOle2Shim: true, enableDispenserManagerFallback: true)` and `NanoServerDataAccessCompatibility.EnsureJet40AndDataAccessSeeded(sharedComDir)`. |
| Wrong decimal parsing (`"12.34"` -> `1234` or error) | European Win32 thread locale active inside VB6/OLEAUT32/Delphi COM DLL. | Wrap calls in `ComAutomationLocaleScope.Enter()` or set `WindowsThreadLocaleId = 0x0409`. |
| `OutOfMemoryException` in 32-bit `win-x86` container | Default 2 GiB PE32 VA cap reached across parallel workers. | Add `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` (4 GiB VA) and configure `MaxOperationsPerSession` recycling. |
