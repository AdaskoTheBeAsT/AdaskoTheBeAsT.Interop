# WkHtml engine with `AdaskoTheBeAsT.Interop` 6.0.0

This note describes how `WkHtmlToXEngine` and its native binding/loader layer map cleanly onto `AdaskoTheBeAsT.Interop.Execution` + `AdaskoTheBeAsT.Interop.Unmanaged` + `AdaskoTheBeAsT.Interop.Unmanaged.Generators` (`6.0.0`).

## Goal

Keep the public behavior and safety guarantees of the WkHtml engine:

- multiple callers can enqueue work concurrently
- all native Qt/wkhtmltox work runs on one dedicated thread (STA on Windows)
- process-global wkhtmltox runtime ownership is enforced (single owner, permanent poison on failed init/teardown)
- native library is pinned for the process lifetime and bound once from one canonical path
- startup failures surface immediately and multi-step rollback preserves every exception
- reentrant calls from the dedicated worker thread or callbacks fail fast instead of deadlocking
- concurrency slots and buffered byte limits are bounded deterministically
- shutdown drains or cancels pending work across the whole pipeline (staging -> native convert -> output delivery -> worker teardown)

## Recommended starting point

For `wkhtmltox` specifically, the recommended starting point is still a single `ExecutionWorker<TSession>` because Qt/wkhtmltox keeps process-global state inside `libwkhtmltox`.

Move to `ExecutionWorkerPool<TSession>` only if you run isolated native layouts or out-of-process workers where global Qt state is not shared across threads.

## Responsibility split (6.0.0)

| `WkHtmlToX` responsibility | `AdaskoTheBeAsT.Interop` 6.0.0 owner |
| --- | --- |
| Cross-platform native path resolution (`runtimes/<rid>/native`, musl fallback) | `NativeLibraryPathResolver` + `NativeLibraryPathResolutionOptions` |
| Process-lifetime native library load + bind (rejecting path conflicts) | `ProcessPinnedLibrary<TWkHtmlApi>` |
| Typed `wkhtmltox` C API binding (`const char*` settings, `out` pointers, optional exports) | `[NativeApi(CallingConvention.Cdecl)]` + `[NativeExport]` + `[NativeUtf8]` (`Interop.Unmanaged.Generators`) |
| Process-global single-owner & poison gate | `NativeRuntimeOwnership` + `NativeRuntimeOwnershipLease` |
| Multi-step init/rollback & teardown exception aggregation | `NativeCleanup.Attempt` + `NativeCleanup.ThrowIfFailed` |
| Scoped UTF-8 settings (`name`, `value`) & pointer validation | `NativeUtf8Input` (1- and 2-string `InvokeWithNullTerminated`), `NativeUtf8View`, `NativeMemoryValidation` |
| Reverse-interop progress/error/warning callbacks | `NativeCallbackExceptionBoundary`, `NativeCallbackTokenTable<TState>`, `NativeCallbackShutdownCoordinator` |
| Dedicated worker thread, STA option, queue, session lifecycle | `ExecutionWorker<WkHtmlToXSession>` + `IExecutionSessionFactory<WkHtmlToXSession>` |
| Fast-fail reentrancy guard on worker thread / startup hooks | `ExecutionWorkerOptions.RejectReentrantCalls = true` + `IExecutionReentrancyGuard` |
| Explicit `Drain` vs `CancelPending` shutdown | `IExecutionDispatcher<TSession>.ShutdownAsync(ExecutionShutdownMode?, CancellationToken)` |
| Bounded concurrency slots & byte budgets | `ExecutionBudgetGate` + `ExecutionBudgetLease` |
| Whole-pipeline admission, `CancelPending` signal, and drained teardown | `ExecutionPipelineCoordinator.ForDispatcher(...)` + `ExecutionPipelineLease` |

## Native binding & process-pinned loading

```csharp
[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class WkHtmlToXNativeApi
{
    [NativeExport("wkhtmltopdf_init")]
    internal partial int PdfInit(int useGraphics);

    [NativeExport("wkhtmltopdf_deinit")]
    internal partial int PdfDeinit();

    [NativeExport("wkhtmltopdf_set_global_setting")]
    internal partial int PdfSetGlobalSetting(
        nint settings,
        [NativeUtf8] string name,
        [NativeUtf8] string value);

    [NativeExport("wkhtmltopdf_get_output")]
    internal partial nint PdfGetOutput(nint converter, out nint data);

    [NativeExport("wkhtmltopdf_extended_qt", Optional = true)]
    internal partial int PdfExtendedQt();
}
```

Load and bind once for the process lifetime:

```csharp
private static readonly ProcessPinnedLibrary<WkHtmlToXNativeApi> PinnedNativeApi = new();
private static readonly NativeRuntimeOwnership RuntimeOwnership = new("wkhtmltox");
```

## Session factory with ownership, rollback, and poisoning

```csharp
internal sealed class WkHtmlToXSessionFactory : IExecutionSessionFactory<WkHtmlToXSession>
{
    private readonly WkHtmlToXConfiguration _configuration;

    public WkHtmlToXSessionFactory(WkHtmlToXConfiguration configuration)
    {
        _configuration = configuration;
    }

    public WkHtmlToXSession CreateSession(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var ownerToken = new object();
        var lease = RuntimeOwnership.AcquireLease(ownerToken);
        var rollbackFailures = new List<Exception>();
        var pdfInitialized = false;

        try
        {
            var api = PinnedNativeApi.GetOrLoad(
                _configuration.ResolvedNativeLibraryPath,
                static library => new WkHtmlToXNativeApi(library));

            if (api.PdfInit(useGraphics: 0) != 1)
            {
                throw new InvalidOperationException("wkhtmltopdf_init failed.");
            }

            pdfInitialized = true;

            // Initialize image module or other subsystems...
            return new WkHtmlToXSession(api, lease);
        }
        catch (Exception ex)
        {
            if (pdfInitialized)
            {
                NativeCleanup.Attempt(
                    () =>
                    {
                        if (PinnedNativeApi.TryGetBinding(out var boundApi) && boundApi.PdfDeinit() != 1)
                        {
                            throw new InvalidOperationException("wkhtmltopdf_deinit failed during rollback.");
                        }
                    },
                    rollbackFailures);
            }

            RuntimeOwnership.Poison(ex);
            NativeCleanup.Attempt(lease.Dispose, rollbackFailures);
            NativeCleanup.ThrowIfFailed(rollbackFailures, ex);
            throw;
        }
    }

    public void DisposeSession(WkHtmlToXSession session)
    {
        var cleanupFailures = new List<Exception>();
        NativeCleanup.Attempt(() => session.TerminateNativeModules(), cleanupFailures);
        if (cleanupFailures.Count > 0)
        {
            RuntimeOwnership.Poison(cleanupFailures[0]);
        }

        NativeCleanup.Attempt(session.OwnershipLease.Dispose, cleanupFailures);
        NativeCleanup.ThrowIfFailed(cleanupFailures);
    }
}
```

## Engine with reentrancy guard, budgets, and pipeline coordination

```csharp
public sealed class WkHtmlToXEngine : IAsyncDisposable, IDisposable
{
    private readonly ExecutionWorker<WkHtmlToXSession> _worker;
    private readonly ExecutionPipelineCoordinator _pipeline;
    private readonly ExecutionBudgetGate _budgetGate;

    public WkHtmlToXEngine(WkHtmlToXConfiguration configuration)
    {
        var options = new ExecutionWorkerOptions
        {
            Name = "WkHtmlToX Engine Worker",
            UseStaThread = true,
            RejectReentrantCalls = true,
            ShutdownMode = ExecutionShutdownMode.Drain,
        };

        _worker = new ExecutionWorker<WkHtmlToXSession>(
            new WkHtmlToXSessionFactory(configuration),
            options);

        _pipeline = ExecutionPipelineCoordinator.ForDispatcher(
            _worker,
            ownsDispatcher: true,
            defaultShutdownMode: ExecutionShutdownMode.Drain,
            disposeTimeout: options.DisposeTimeout);

        _budgetGate = new ExecutionBudgetGate(
            maxConcurrentOperations: configuration.MaxConcurrentOperations,
            maxTotalBytes: configuration.MaxTotalBufferedBytes,
            maxBytesPerReservation: configuration.MaxBytesPerDocument);
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _worker.InitializeAsync(cancellationToken);

    public async Task<byte[]> ConvertPdfAsync(
        WkHtmlToXDocument document,
        CancellationToken cancellationToken = default)
    {
        using var pipelineLease = _pipeline.Enter();
        if (!_budgetGate.TryAcquire(document.EstimatedBytes, out var budgetLease))
        {
            throw new InvalidOperationException("WkHtmlToX concurrency or byte budget exceeded.");
        }

        using (budgetLease)
        {
            _pipeline.ThrowIfPendingCancellationRequested();
            return await _worker.ExecuteAsync(
                (session, token) => session.ConvertPdf(document, token),
                cancellationToken).ConfigureAwait(false);
        }
    }

    public Task ShutdownAsync(
        ExecutionShutdownMode? shutdownMode = null,
        CancellationToken cancellationToken = default) =>
        _pipeline.ShutdownAsync(shutdownMode, cancellationToken);

    public ValueTask DisposeAsync() => _pipeline.DisposeAsync();

    public void Dispose() => _pipeline.Dispose();
}
```

## What disappears from `WkHtmlToX`

With `AdaskoTheBeAsT.Interop` `6.0.0`, `WkHtmlToX` no longer needs bespoke implementations of:

- dedicated thread management, startup handshake, and work-item queueing
- thread-local reentrancy checks and worker-thread self-deadlock guards
- process-global native runtime ownership and poison flags
- process-pinned native library caching and path-conflict verification
- multi-step rollback exception collection (`NativeCleanup`)
- concurrency-slot and byte-budget reservation counters (`ExecutionBudgetGate`)
- whole-pipeline admission, `CancelPending` signalling, and drained teardown (`ExecutionPipelineCoordinator`)
- hand-written `delegate*` / `UnmanagedFunctionPointer` boilerplate for `wkhtmltox` exports (`[NativeApi]` / `[NativeExport]` / `[NativeUtf8]`)
