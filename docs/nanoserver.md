# Windows Nano Server 2025 Cooperation Guide

> How `AdaskoTheBeAsT.Interop.COM`, `AdaskoTheBeAsT.Interop.Threading`, `AdaskoTheBeAsT.Interop.Execution` (`Execution.Hosting`), and `AdaskoTheBeAsT.Interop.Unmanaged` (`Unmanaged.Generators`) cooperate to run registration-free COM, STA worker pools, and isolated native DLLs inside **Windows Nano Server 2025 (`ltsc2025`)** x64 and x86 containers.

---

## Find your way

- [1. Why Nano Server 2025 breaks classic Windows interop](#1-why-nano-server-2025-breaks-classic-windows-interop)
- [2. Stock Nano Server vs. `adaskothebeast/nanoserver` images](#2-stock-nano-server-vs-adaskothebeastnanoserver-images)
- [3. How all four package families cooperate on Nano Server](#3-how-all-four-package-families-cooperate-on-nano-server)
- [4. End-to-end Nano Server STA + COM + Isolated Native Worker Pool sample](#4-end-to-end-nano-server-sta--com--isolated-native-worker-pool-sample)
- [5. `NanoServerOptions`, environment variables, and opt-in compatibility shims](#5-nanoserveroptions-environment-variables-and-opt-in-compatibility-shims)
- [6. Container & Dockerfile checklist (x64 and x86)](#6-container--dockerfile-checklist-x64-and-x86)
- [7. Troubleshooting matrix](#7-troubleshooting-matrix)

---

## 1. Why Nano Server 2025 breaks classic Windows interop

Windows Nano Server (`mcr.microsoft.com/windows/nanoserver:ltsc2025`) is a headless OneCore container image that omits several Win32 subsystems present on Desktop Windows and Windows Server Core:

1. **No Side-by-Side (`sxs.dll` / `sxssrv.dll`):** `KernelBase!CreateActCtxW` checks `PEB->ApiSetMap` for `ext-ms-win-kernel32-sidebyside-l1-1-0`, which has **zero host targets** in Nano Server's kernel-sealed `apisetschema.dll`. Every `CreateActCtxW` call fails with Win32 error **`1` (`ERROR_INVALID_FUNCTION`)**. Copying `sxs.dll` next to the app does not bypass the kernel-sealed API-set map.
2. **No Win32k GUI subsystem (`win32u.dll` / full `user32.dll`):** Unshimmed `combase!CoInitializeEx(NULL, COINIT_APARTMENTTHREADED)` fails with **`0x80004001` (`E_NOTIMPL`)** because STA apartments require `RegisterClassExW` / `CreateWindowExW` to create the hidden `OleMainThreadWndClass` message window.
3. **Relocated legacy umbrella forwarders:** Legacy forwarder stubs (`kernel32.dll`, `user32.dll`, `advapi32.dll`, `ole32.dll`) live in `C:\Windows\System32\forwarders` (x64) or `C:\Windows\SysWOW64\forwarders` (x86) rather than directly in `System32` / `SysWOW64`, causing `ERROR_MOD_NOT_FOUND (126)` when loading native DLLs unless `forwarders` is on `PATH`.
4. **Omitted legacy OLE2 & MDAC/Jet metadata:** Older Nano Server images omit legacy OLE2 exports (`OleRun`, `OleSaveToStream`, `OleLoadFromStream`, `CoInitialize`, `OleInitialize`, `OleUninitialize`), `comsvcs.dll` (`CLSID_DispenserManager`), and private x86 data-access registry metadata.

---

## 2. Stock Nano Server vs. `adaskothebeast/nanoserver` images

`AdaskoTheBeAsT.Interop.COM` cooperates seamlessly with **both** stock Microsoft Nano Server images and `adaskothebeast/nanoserver` base images (which ship the native OS-level `nanoserver_sta_shim.dll`):

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│                     Windows Nano Server 2025 Container                       │
│                                                                              │
│  Layer 1 — OS-level native shim (when on `adaskothebeast/nanoserver`):       │
│    nanoserver_sta_shim.dll loaded at PE DLL_PROCESS_ATTACH before CLR starts │
│    -> [STAThread] Main() works immediately; pure native C++ STA/window loop  │
│    -> advertises capabilities via NanoServerStaShim_GetCapabilities          │
│                                                                              │
│  Layer 2 — In-process W^X shims (`AdaskoTheBeAsT.Interop.COM`):              │
│    [ModuleInitializer] detects missing win32u.dll -> appends forwarders PATH │
│    -> If OS shim present: defers STA/OLE2/Dispenser capabilities to OS shim  │
│    -> If stock Nano Server: activates W^X NanoServerStaShim + WindowManager  │
│       (PAGE_READWRITE -> patch IAT -> restore original protection; no RWX)   │
│    -> Always provides SxS manifest fallback:                                 │
│       .manifest XML -> LoadLibraryExW -> DllGetClassObject                   │
│       -> apartment-scoped combase!CoRegisterClassObject / CoRevokeClassObject│
└──────────────────────────────────────────────────────────────────────────────┘
```

| Deployment option | STA & Win32 message queue | Registration-free COM (`.manifest`) | Legacy OLE2 / `CLSID_DispenserManager` |
| --- | --- | --- | --- |
| **`adaskothebeast/nanoserver` + `AdaskoTheBeAsT.Interop.COM` (Recommended)** | Handled natively by `nanoserver_sta_shim.dll` before CLR startup; zero managed reverse-P/Invoke overhead; `[STAThread]` on `Main()` works out of the box. | Handled automatically by `AdaskoTheBeAsT.Interop.COM` (`DllGetClassObject` + `CoRegisterClassObject`). | Automatically defers to OS shim capabilities when advertised, or falls back to opt-in W^X shims on older images. |
| **Stock `mcr.microsoft.com/windows/nanoserver:ltsc2025` + `AdaskoTheBeAsT.Interop.COM`** | Handled automatically by built-in W^X `NanoServerStaShim` + `NanoServerWindowManager` (no Dockerfile/OS image changes required). Call `NanoServerOptions.PrepareProcess()` before starting STA threads. | Handled automatically by `AdaskoTheBeAsT.Interop.COM`. | Opt in via `NanoServerOptions.PrepareProcess(enableLegacyOle2Shim: true, enableDispenserManagerFallback: true)` or environment variables. |
| **Desktop Windows / Windows Server Core** | Native OS Win32k/STA subsystem (`IsNanoServerHost == false`, shims stay inactive). | Native Win32 SxS `CreateActCtxW` (or opt into `ComActivationOptions.ForceInProcessFallback = true` for isolated parallel STA workers). | Native OS components. |

---

## 3. How all four package families cooperate on Nano Server

The four families have **zero cross-family NuGet dependencies**, so you compose them cleanly at your application's DI/startup boundary:

| Role | Package(s) | Key APIs on Nano Server |
| --- | --- | --- |
| **1. Process startup & host detection** | `AdaskoTheBeAsT.Interop.COM` | `NanoServerOptions.PrepareProcess(...)`, `NanoServerOptions.IsNanoServerHost`, opt-in `NanoServerDataAccessCompatibility.EnsureDataAccessSeeded()` / `EnsureJet40AndDataAccessSeeded(sharedComDir)` (x86 only). |
| **2. Dedicated STA worker pool & session leasing** | `AdaskoTheBeAsT.Interop.Execution` + `Execution.Hosting` + `Execution.DependencyInjection` | `ExecutionPoolConfiguration.ConfigureStaPool(options, new ExecutionStaPoolOptions { BeforeThreadStart = ..., OnWorkerThreadStart = ..., CreateWorkerThreadScope = ..., MaxStackSize = ... })`, `LeasedExecutionSessionFactory<TSession, TLease>`, `ExecutionBudgetGate`, `ExecutionPipelineCoordinator`. |
| **3. STA verification, apartment scopes & locale/FPU hygiene** | `AdaskoTheBeAsT.Interop.Threading` | `StaWorkerHooks.VerifyNativeStaOnWindows`, `StaWorkerHooks.EnterOleStaScopeOnWindows`, `ThreadAffinity`, `ThreadCultureScope` (`0x0409` en-US), `SingleThreadedApartmentTaskScheduler` (`BeforeThreadStart`, `ResetFloatingPointMaskAfterWorkItem`). |
| **4. Registration-free COM activation & teardown** | `AdaskoTheBeAsT.Interop.COM` | `ComStaRuntimeLease.Activate(...)` (auto-prewarms lazy CoreCLR STA `OleMainThreadWndClass` via `NanoServerOptions.EnsureCurrentStaThreadInitialized()`), `ScopedComInstance<T>`, `ComManifestRewriter`, `ComAutomationLocaleScope`, `ComRuntime.FinalRelease`, `ComErrorDiagnostics`, `ComModuleQuirks`. |
| **5. Native DLL loading, per-worker isolation, `[NativeApi]` bindings & x86 LAA** | `AdaskoTheBeAsT.Interop.Unmanaged` + `Unmanaged.Generators` | `NativeLibraryPathResolver`, `IsolatedLibrarySet` + `WorkerSlotAllocator` + `PeImageEditor`, `ProcessPinnedLibrary<TApi>`, `[NativeApi]`/`[NativeExport]`, `NativeExecutionGuard.EnterFrame()`, `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` for 4 GiB VA on `win-x86`. |

### Why startup ordering matters on Nano Server

1. **Call `NanoServerOptions.PrepareProcess(...)` once on the startup thread before any STA worker thread starts** (and pass it to `ExecutionStaPoolOptions.BeforeThreadStart` or `SingleThreadedApartmentTaskSchedulerOptions.BeforeThreadStart` as defense in depth). This ensures `forwarders` is in `PATH`, base system DLLs are preloaded, and OS/in-process shims are initialized before concurrent STA threads race on first-use discovery.
2. **Pre-warm CoreCLR STA threads before contended locks:** CoreCLR initializes managed `ApartmentState.STA` threads via internal `RoInitialize` flags that defer `OleMainThreadWndClass` creation until explicit `CoInitializeEx(0, COINIT_APARTMENTTHREADED)`. Both `ComStaRuntimeLease.Activate(...)` and `Executor` invoke `NanoServerOptions.EnsureCurrentStaThreadInitialized()` automatically, and `StaWorkerHooks.EnterOleStaScopeOnWindows` enters a balanced STA+OLE scope on each worker thread.
3. **Never let an isolated worker overwrite shared registry or shared manifest state:** Use `ComManifestRewriter` to stage per-worker manifests (renaming DLLs and stripping licensee `<description>` PII), combine with `IsolatedLibrarySet` + `WorkerSlotAllocator` (`LeasedExecutionSessionFactory<TSession, WorkerSlotLease>`), and enable `ComActivationOptions.ForceInProcessFallback = true` with `PreloadModules = true` and `UnloadModulesOnDeactivate = true` when sessions recycle.

---

## 4. End-to-end Nano Server STA + COM + Isolated Native Worker Pool sample

This example wires all four families together in a Generic Host / ASP.NET Core service that runs identically on Desktop Windows, Windows Server Core, stock Windows Nano Server 2025, and `adaskothebeast/nanoserver`:

```csharp
using System;
using System.IO;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.COM;
using AdaskoTheBeAsT.Interop.Execution;
using AdaskoTheBeAsT.Interop.Execution.Hosting;
using AdaskoTheBeAsT.Interop.Threading;
using AdaskoTheBeAsT.Interop.Unmanaged;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// 1. Prepare Nano Server forwarders and shims ONCE before starting STA worker pools.
if (OperatingSystem.IsWindows())
{
    NanoServerOptions.PrepareProcess(
        enableLegacyOle2Shim: true,
        enableDispenserManagerFallback: false);

    // Optional: only when hosting private x86 legacy MDAC/Jet 4.0 data-access components on Nano Server.
    if (NanoServerOptions.IsNanoServerHost && NanoServerDataAccessCompatibility.IsAvailable())
    {
        NanoServerDataAccessCompatibility.EnsureDataAccessSeeded();
    }
}

var builder = Host.CreateApplicationBuilder(args);

string isolationRoot = Path.Combine(Path.GetTempPath(), "CalcWorkers");
var slotAllocator = new WorkerSlotAllocator(maxExclusive: 4, preferThreadStickySlot: true);

// 2. Register an STA worker pool with leased worker slots and Nano Server lifecycle hooks.
builder.Services.AddExecutionWorkerPoolHostedService<CalcWorkerSession, WorkerSlotLease>(
    acquireLease: (_, context, _) => slotAllocator.Acquire(preferredSlot: context.WorkerIndex),
    createSession: (_, lease, context, _) => CalcWorkerSession.Create(isolationRoot, context.WorkerIndex, lease),
    configure: (_, options) => ExecutionPoolConfiguration.ConfigureStaPool(
        options,
        new ExecutionStaPoolOptions
        {
            Name = "NanoServer-CalcPool",
            WorkerCount = 4,
            QueueCapacity = 64,
            MaxOperationsPerSession = 500,
            MaxStackSize = 4 * 1024 * 1024, // 4 MiB for deep native/Fortran/Delphi stacks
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
        }));

using var host = builder.Build();
await host.StartAsync();

var dispatcher = host.Services.GetRequiredService<IExecutionDispatcher<CalcWorkerSession>>();
double result = await dispatcher.ExecuteValueAsync(
    static (session, ct) =>
    {
        ct.ThrowIfCancellationRequested();
        return session.Calculate("1234.56");
    },
    timeout: TimeSpan.FromSeconds(15));

Console.WriteLine($"Result: {result}");
await host.StopAsync();

// 3. Per-worker session combining isolated native [NativeApi] + registration-free COM lease.
//    (Alternative: when CreateWorkerThreadScope already owns the STA apartment and you want lazy per-call
//     or retained COM activation, wrap Executor.Activate(...) in ScopedComInstance<ISampleEngine> directly
//     instead of nesting it inside ComStaRuntimeLease.)
internal sealed class CalcWorkerSession : IDisposable
{
    private readonly ThreadAffinity _affinity;
    private readonly IsolatedLibrarySet _librarySet;
    private readonly ComStaRuntimeLease _comLease;
    private readonly ISampleEngine _comEngine;
    private readonly SampleNativeApi _nativeApi;

    private CalcWorkerSession(
        ThreadAffinity affinity,
        IsolatedLibrarySet librarySet,
        ComStaRuntimeLease comLease,
        ISampleEngine comEngine,
        SampleNativeApi nativeApi)
    {
        _affinity = affinity;
        _librarySet = librarySet;
        _comLease = comLease;
        _comEngine = comEngine;
        _nativeApi = nativeApi;
    }

    public static CalcWorkerSession Create(string isolationRoot, int workerIndex, WorkerSlotLease slotLease)
    {
        var affinity = ThreadAffinity.Capture();
        string sourceDir = Path.Combine(AppContext.BaseDirectory, "native");

        // Stage isolated DLLs and rewrite PE import tables for this worker slot.
        var librarySet = IsolatedLibrarySet.Create(new IsolatedLibrarySetOptions
        {
            SourceDirectory = sourceDir,
            IsolationRootDirectory = isolationRoot,
            WorkerIndex = slotLease.SlotIndex,
            NamespaceId = "CalcPool",
            Generation = slotLease.Generation,
            RequireAsciiWorkerPaths = true,
            MaxWorkerFilePathLength = 240,
            Modules =
            [
                new IsolatedModuleSpecification("native", "NativeCalc.dll"),
            ],
        });

        ComStaRuntimeLease? comLease = null;
        try
        {
            var nativeApi = new SampleNativeApi(librarySet["native"]);

            // Stage a worker-specific SxS manifest (works with OS SxS on Desktop and automatic fallback on Nano Server).
            string workerManifest = Path.Combine(librarySet.WorkerDirectory, "SampleCom.manifest");
            string workerComDll = Path.Combine(sourceDir, "SampleCom.dll");
            ComManifestRewriter
                .FromFile(Path.Combine(sourceDir, "SampleCom.manifest"))
                .WithAssemblyIdentityName($"SampleCom.Worker{workerIndex:D2}")
                .StripDescriptions()
                .SaveIfChanged(workerManifest);

            var activationOptions = new ComActivationOptions
            {
                ForceInProcessFallback = true,
                PreloadModules = true,
                UnloadModulesOnDeactivate = true,
                PumpPendingMessages = false,
            };

            comLease = ComStaRuntimeLease.Activate(
                workerComDll,
                workerManifest,
                activationOptions,
                initializeOle: true);

            // CreateInstance tracks the RCW inside comLease.ActivationScope so comLease.Dispose()
            // releases the RCW first, revokes class factories, unloads modules, and balances STA/OLE teardown.
            var created = comLease.ActivationScope.CreateInstance<ISampleEngine>(typeof(SampleEngineClass).GUID);
            if (!created.Success)
            {
                throw created.Exception!;
            }

            return new CalcWorkerSession(affinity, librarySet, comLease, created.Value!, nativeApi);
        }
        catch
        {
            comLease?.Dispose();
            librarySet.Dispose();
            throw;
        }
    }

    public double Calculate(string input)
    {
        _affinity.ThrowIfWrongThread(nameof(CalcWorkerSession));

        // Guard FPU control word + Win32 error mode and pin Win32 thread locale 0x0409 (en-US).
        using (NativeExecutionGuard.EnterFrame())
        using (ComAutomationLocaleScope.Enter())
        {
            int hr = _comEngine.Compute(input, out double comValue);
            if (hr < 0)
            {
                throw ComErrorDiagnostics.CreateExceptionForHr(hr);
            }

            return _nativeApi.Scale(comValue);
        }
    }

    public void Dispose()
    {
        _comLease.Dispose();
        _librarySet.Dispose();
    }
}

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class SampleNativeApi
{
    [NativeExport("calc_scale")]
    public partial double Scale(double value);
}

[ComImport, Guid("00000000-0000-0000-0000-000000000001"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISampleEngine
{
    [PreserveSig]
    int Compute([MarshalAs(UnmanagedType.BStr)] string input, out double output);
}

[ComImport, Guid("00000000-0000-0000-0000-000000000002")]
internal class SampleEngineClass;
```

---

## 5. `NanoServerOptions`, environment variables, and opt-in compatibility shims

| Environment Variable | Runtime API (`NanoServerOptions`) | Default | Purpose |
| --- | --- | --- | --- |
| `ADASKO_NANOSERVER_DISABLE_SXS_FALLBACK=1` | `EnableSxsFallback` | `true` | Enables automatic manifest-driven `DllGetClassObject` + `CoRegisterClassObject` fallback when `CreateActCtxW` returns `ERROR_INVALID_FUNCTION` / `ERROR_NOT_SUPPORTED` / `ERROR_CALL_NOT_IMPLEMENTED`. |
| `ADASKO_NANOSERVER_DISABLE_STA_SHIM=1` | `EnableStaShim` | `true` | Enables the built-in W^X in-process STA & Win32 message-queue shim on stock Nano Server (`win32u.dll` absent). |
| `NANOSERVER_DISABLE_STA_SHIM=1` | `ForceInProcessStaShim` / `RefreshStaState()` | `false` | Controls the OS-level native `nanoserver_sta_shim.dll` in `adaskothebeast/nanoserver` images. Setting both `ADASKO_NANOSERVER_DISABLE_STA_SHIM=1` and `NANOSERVER_DISABLE_STA_SHIM=1` restores raw unshimmed Nano Server behavior. |
| `ADASKO_NANOSERVER_ENABLE_LEGACY_OLE2_SHIM=1` | `EnableLegacyOle2Shim` | `false` | Opt-in W^X IAT shim for `OleRun`, `OleSaveToStream`, `OleLoadFromStream`, `CoInitialize`, `OleInitialize`, and `OleUninitialize` on older Nano Server images when the OS shim does not advertise OLE2 capability. |
| `ADASKO_NANOSERVER_ENABLE_DISPENSER_MANAGER_FALLBACK=1` | `EnableDispenserManagerFallback` | `false` | Opt-in static-lifetime pure native W^X `CLSID_DispenserManager` provider for MDAC / OLE DB / Jet 4.0 consumers when `comsvcs.dll` and OS shim capability are absent. |
| *(host detection)* | `IsNanoServerHost` | *(detected)* | Returns `true` when running on Windows Nano Server (`win32u.dll` absent). Use instead of probing `win32u.dll` manually. |
| *(diagnostics)* | `IsInProcessStaShimActive`, `IsLegacyOle2ShimActive`, `IsDispenserManagerFallbackActive` | *(detected)* | Inspect which in-process W^X shims are currently active. |
| *(startup)* | `PrepareProcess()` / `PrepareProcess(bool enableLegacyOle2Shim, bool enableDispenserManagerFallback = false)` | *(idempotent)* | Monotonically enables opt-in shims, adds `forwarders` to `PATH`, preloads base COM DLLs, and initializes the STA host before worker pools launch. |
| *(per-thread)* | `EnsureCurrentStaThreadInitialized()` | *(idempotent)* | Pre-warms `OleMainThreadWndClass` on lazy CoreCLR STA threads (called automatically by `Executor` and `ComStaRuntimeLease`). |
| *(x86 data access)* | `NanoServerDataAccessCompatibility.EnsureDataAccessSeeded()` / `EnsureJet40AndDataAccessSeeded(sharedComDir)` | *(opt-in)* | Seeds 32-bit `HKCU` metadata for private legacy data-access / Jet 4.0 components on x86 Nano Server when the compatibility forwarder is present (see [ADR-0040](com/adr/0040-nano-server-data-access-compatibility.md)). |

---

## 6. Container & Dockerfile checklist (x64 and x86)

- **Include `forwarders` in `PATH`:** Ensure `C:\Windows\System32\forwarders` (x64) and/or `C:\Windows\SysWOW64\forwarders` (x86) are on `PATH` in the Dockerfile so native DLLs loaded before `AdaskoTheBeAsT.Interop.COM` initializes can still resolve `kernel32.dll`, `user32.dll`, `advapi32.dll`, and `ole32.dll`.
- **Bundle matching VC++ / compiler runtimes:** Copy matching x86 or x64 `vcruntime140.dll`, `vcruntime140_1.dll` (x64), `msvcp140.dll`, or Fortran/Delphi runtime DLLs alongside your native modules (or into `System32` / `SysWOW64`).
- **32-bit `win-x86` apphosts in containers:**
  - Set `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` in your `.csproj` (via `AdaskoTheBeAsT.Interop.Unmanaged`'s `buildTransitive` target) to stamp PE32 `IMAGE_FILE_LARGE_ADDRESS_AWARE` and double virtual address space from 2 GiB to 4 GiB on 64-bit Windows hosts.
  - When invoking a framework-dependent 32-bit `.exe` apphost directly, ensure `DOTNET_ROOT` and `DOTNET_ROOT_X86` point to the 32-bit .NET runtime directory (for example `C:\Program Files (x86)\dotnet`).
- **Never run `regsvr32` in the container build:** Keep COM servers registration-free via `.manifest` + `ComExecutor` / `ComStaRuntimeLease` / `ComClassFactory`.
- **Use short ASCII isolation paths when legacy DLLs require them:** Set `IsolatedLibrarySetOptions.RequireAsciiWorkerPaths = true` and `MaxWorkerFilePathLength = 240` (or shorter if a legacy VB6/Delphi/Fortran engine uses fixed `MAX_PATH` buffers), and point `IsolationRootDirectory` at a short container path such as `C:\w`.
- **Pin Win32 thread locale `0x0409` (`en-US`) for VB6 / OLEAUT32 / Delphi decimal parsing:** Wrap calls in `ComAutomationLocaleScope.Enter()` or set `WindowsThreadLocaleId = 0x0409` on `SingleThreadedApartmentTaskSchedulerOptions` / `ThreadCultureScope`.

---

## 7. Troubleshooting matrix

| Error / Symptom | Likely Cause on Nano Server | Fix |
| --- | --- | --- |
| `ERROR_INVALID_FUNCTION (1)` from `CreateActCtxW` | `NanoServerOptions.EnableSxsFallback` was disabled (`ADASKO_NANOSERVER_DISABLE_SXS_FALLBACK=1`). | Leave `EnableSxsFallback = true` (default) or set `ComActivationOptions.ForceInProcessFallback = true`. |
| `0x80004001` (`E_NOTIMPL`) setting `ApartmentState.STA` or calling `CoInitializeEx(STA)` | Both OS shim (`nanoserver_sta_shim.dll`) and in-process shim were disabled, or STA thread started before `AdaskoTheBeAsT.Interop.COM` initialized. | Call `NanoServerOptions.PrepareProcess()` at startup before starting STA threads; ensure `ADASKO_NANOSERVER_DISABLE_STA_SHIM` is not set. |
| `ERROR_MOD_NOT_FOUND (126)` loading a native or COM DLL | Missing `C:\Windows\System32\forwarders` (`SysWOW64\forwarders` on x86) on `PATH`, missing VC++/Delphi/Fortran runtime DLL, or missing sibling dependency. | Add `forwarders` to container `PATH`, bundle runtime DLLs, and keep sibling DLLs adjacent to the target DLL (the loader uses `LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS`). |
| `0x80010106` (`RPC_E_CHANGED_MODE`) | Current thread already initialized COM in MTA while manifest/options require STA (or vice versa). | Run STA COM components on a dedicated STA thread (`ExecutionWorkerPool` with `UseStaThread = true` or `SingleThreadedApartmentTaskScheduler`). |
| Intermittent deadlock or crash on first concurrent STA COM activation | Lazy CoreCLR STA threads racing on `OleMainThreadWndClass` under a managed lock. | Call `NanoServerOptions.PrepareProcess()` at startup and activate via `ComStaRuntimeLease.Activate(...)` or `StaWorkerHooks.EnterOleStaScopeOnWindows`. |
| `CLASS_E_CLASSNOTAVAILABLE` (`0x80040111`) for MDAC / OLE DB / Jet 4.0 | `CLSID_DispenserManager` or x86 private data-access metadata missing on minimal Nano Server image. | Call `NanoServerOptions.PrepareProcess(enableLegacyOle2Shim: true, enableDispenserManagerFallback: true)` and (for private x86 providers) `NanoServerDataAccessCompatibility.EnsureJet40AndDataAccessSeeded(sharedComDir)`. |
| `OutOfMemoryException` or native allocation failure in 32-bit `win-x86` container | Default 2 GiB PE32 virtual address ceiling reached across parallel worker pools. | Enable `<EnableLargeAddressAwareAppHost>true</EnableLargeAddressAwareAppHost>` (4 GiB VA) and recycle sessions via `MaxOperationsPerSession`. |

---

## See also

- [COM Family Guide — Windows Nano Server 2025](com/README.md#windows-nano-server-2025-and-headless-containers)
- [Threading + COM Integration Guide](threading/using-with-adaskothebeast-interop-com.md)
- [Source Generator & Native ABI Guide](unmanaged/generators.md)
- [Complete String & Type Mapping Cookbook](unmanaged/type-mapping-samples.md)
- [COM ADRs 0023, 0024, 0031, 0036, 0040, 0041](com/adr/README.md)
