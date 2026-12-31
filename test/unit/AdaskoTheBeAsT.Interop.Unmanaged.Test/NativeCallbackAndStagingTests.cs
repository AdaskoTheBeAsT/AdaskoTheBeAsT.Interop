using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121
#pragma warning disable CA2000, IDISP001, IDISP004, IDISP016, MA0051, S6640, SCS0018, SEC0116

public class NativeCallbackAndStagingTests
{
    [Fact]
    public void NativeAttributes_ExposeExpectedDefaultsAndConfiguredValues()
    {
        var defaultApi = new NativeApiAttribute();
        defaultApi.CallingConvention.Should().Be(default);
        defaultApi.SetLastError.Should().BeFalse();
        defaultApi.SetLastError = true;
        defaultApi.SetLastError.Should().BeTrue();

        var stdCallApi = new NativeApiAttribute(CallingConvention.StdCall) { SetLastError = true };
        stdCallApi.CallingConvention.Should().Be(CallingConvention.StdCall);
        stdCallApi.SetLastError.Should().BeTrue();

        var defaultExport = new NativeExportAttribute();
        defaultExport.Name.Should().BeEmpty();
        defaultExport.AlternateNames.Should().BeNull();
        defaultExport.Optional.Should().BeFalse();
        defaultExport.CallingConvention.Should().Be(default);
        defaultExport.SetLastError.Should().BeFalse();

        var namedExport = new NativeExportAttribute("native_fn")
        {
            AlternateNames = ["native_fn_v2"],
            Optional = true,
            CallingConvention = CallingConvention.Cdecl,
            SetLastError = true,
        };
        namedExport.Name.Should().Be("native_fn");
        namedExport.AlternateNames.Should().Equal("native_fn_v2");
        namedExport.Optional.Should().BeTrue();
        namedExport.CallingConvention.Should().Be(CallingConvention.Cdecl);
        namedExport.SetLastError.Should().BeTrue();

        var ansiAttr = new NativeAnsiAttribute();
        ansiAttr.Strict.Should().BeTrue();
        ansiAttr.Strict = false;
        ansiAttr.Strict.Should().BeFalse();
    }

    [Fact]
    public void NativeCallbackToken_CoversEncodingDecodingEqualityFormattingAndWraparound()
    {
        var invalid = NativeCallbackToken.Invalid;
        invalid.IsValid.Should().BeFalse();
        invalid.ToIntPtr().Should().Be(IntPtr.Zero);
        NativeCallbackToken.MaxSlotCapacity.Should().BePositive();
        NativeCallbackToken.TryDecode(invalid, out var invalidSlot, out var invalidGen).Should().BeFalse();
        invalidSlot.Should().Be(-1);
        invalidGen.Should().Be(0u);

        var zeroGenToken = NativeCallbackToken.FromIntPtr((IntPtr)5);
        NativeCallbackToken.TryDecode(zeroGenToken, out _, out _).Should().BeFalse();

        var token1 = NativeCallbackToken.Encode(slotIndex: 7, generation: 3u);
        var token2 = NativeCallbackToken.FromIntPtr(token1.ToIntPtr());
        var token3 = NativeCallbackToken.Encode(slotIndex: 7, generation: 4u);

        token1.IsValid.Should().BeTrue();
        (token1 == token2).Should().BeTrue();
        (token1 != token2).Should().BeFalse();
        (token1 != token3).Should().BeTrue();
        token1.Equals((object)token2).Should().BeTrue();
        token1.Equals(obj: "not-a-token").Should().BeFalse();
        token1.Equals(obj: null).Should().BeFalse();
        token1.GetHashCode().Should().Be(token2.GetHashCode());
        token1.ToString().Should().StartWith("NativeCallbackToken(0x");

        NativeCallbackToken.TryDecode(token1, out var decodedSlot, out var decodedGen).Should().BeTrue();
        decodedSlot.Should().Be(7);
        decodedGen.Should().Be(3u);

        var maxGen = IntPtr.Size == 8 ? uint.MaxValue : 0xFFFFu;
        NativeCallbackToken.NextGeneration(maxGen).Should().Be(1u);
        NativeCallbackToken.NextGeneration(1u).Should().Be(2u);
    }

    [Fact]
    public void NativeCallbackTokenTable_CoversValidationRetainResolveReleaseAndDrainIdle()
    {
        Action zeroCapacity = () => _ = new NativeCallbackTokenTable<string>(initialCapacity: 0);
        zeroCapacity.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("initialCapacity");

        var recycled = new List<string>();
        var table = new NativeCallbackTokenTable<string>(initialCapacity: 2, onRecycled: recycled.Add);

        Action badOwners = () => _ = table.Register("bad", initialOwnerCount: 0);
        badOwners.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("initialOwnerCount");

        // Trigger internal array resize past initialCapacity = 2
        var t1 = table.Register("op-1", initialOwnerCount: 1);
        var t2 = table.Register("op-2", initialOwnerCount: 1);
        _ = table.Register("op-3", initialOwnerCount: 1);
        table.TotalRegisteredCount.Should().Be(3);
        table.ActiveCount.Should().Be(3);

        // TryResolve and TryRetain on live tokens
        table.TryResolve(t1, out var resolved).Should().BeTrue();
        resolved.Should().Be("op-1");
        table.TryRetain(t1).Should().BeTrue();

        // Invalid token lookups increment StaleLookupCount
        table.TryResolve(NativeCallbackToken.Invalid, out var missing).Should().BeFalse();
        missing.Should().BeNull();
        table.TryRetain(NativeCallbackToken.Invalid).Should().BeFalse();
        table.TryEnterCallback(NativeCallbackToken.Invalid, out var invalidLease).Should().BeFalse();
        invalidLease.IsActive.Should().BeFalse();
        table.Release(NativeCallbackToken.Invalid).Should().BeFalse();
        table.StaleLookupCount.Should().Be(4);

        // Invalid release count throws
        Action badReleaseCount = () => _ = table.Release(t1, count: 0);
        badReleaseCount.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("count");

        // Partial release (owner count 2 -> 1) keeps slot live; second release recycles it
        table.Release(t1, count: 1).Should().BeTrue();
        table.TryResolve(t1, out _).Should().BeTrue();
        table.Release(t1, count: 1).Should().BeTrue();
        recycled.Should().ContainSingle().Which.Should().Be("op-1");
        table.TotalRecycledCount.Should().Be(1);

        // Stale lookups on recycled token
        table.TryResolve(t1, out _).Should().BeFalse();
        table.TryRetain(t1).Should().BeFalse();
        table.TryEnterCallback(t1, out _).Should().BeFalse();
        table.Release(t1).Should().BeFalse();

        // DrainIdle drains idle slot (t3) while leaving in-flight callback slot (t2) untouched
        var drained = new List<string>();
        table.TryEnterCallback(t2, out var activeLease).Should().BeTrue();
        using (activeLease)
        {
            var drainedCount = table.DrainIdle(drained.Add);
            drainedCount.Should().Be(1);
            drained.Should().Equal("op-3");
            table.ActiveCount.Should().Be(1);
            table.InFlightCallbackCount.Should().Be(1);
        }

        // Now t2 is idle too; DrainIdle drains it, and subsequent DrainIdle returns 0
        table.DrainIdle(drained.Add).Should().Be(1);
        drained.Should().Equal("op-3", "op-2");
        table.DrainIdle().Should().Be(0);
        table.ActiveCount.Should().Be(0);
    }

    [Fact]
    public void NativeCallbackExceptionBoundary_CoversAllInvokeOverloadsCaptureResetAndValidation()
    {
        var boundary = new NativeCallbackExceptionBoundary();
        boundary.HasException.Should().BeFalse();
        boundary.CapturedException.Should().BeNull();
        boundary.ThrowIfFaulted();

        Action nullCapture = () => boundary.Capture(exception: null!);
        nullCapture.Should().Throw<ArgumentNullException>();
        Action nullFunc = () => _ = boundary.Invoke((Func<int>)null!, fallbackResult: -1);
        nullFunc.Should().Throw<ArgumentNullException>();
        Action nullStateFunc = () => _ = boundary.Invoke(1, (Func<int, int>)null!, fallbackResult: -1);
        nullStateFunc.Should().Throw<ArgumentNullException>();
        Action nullAction = () => boundary.Invoke((Action)null!);
        nullAction.Should().Throw<ArgumentNullException>();
        Action nullStateAction = () => boundary.Invoke(1, (Action<int>)null!);
        nullStateAction.Should().Throw<ArgumentNullException>();

        // Func<TResult> success & fault
        boundary.Invoke(static () => 42, fallbackResult: -1).Should().Be(42);
        boundary.Invoke<int>(static () => throw new InvalidOperationException("first-func"), fallbackResult: -7).Should().Be(-7);
        boundary.HasException.Should().BeTrue();
        boundary.CapturedException.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("first-func");

        // Second fault preserves the first exception
        boundary.Invoke(static () => throw new InvalidOperationException("second-ignored"));
        boundary.CapturedException.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("first-func");

        boundary.Reset();
        boundary.HasException.Should().BeFalse();
        boundary.CapturedException.Should().BeNull();

        // Action success & fault
        var ran = false;
        boundary.Invoke(() => ran = true);
        ran.Should().BeTrue();
        boundary.Invoke(static () => throw new InvalidOperationException("void-fault"));
        boundary.CapturedException.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("void-fault");

        boundary.Reset();

        // Action<TState> success & fault
        var capturedState = 0;
        boundary.Invoke(99, s => capturedState = s);
        capturedState.Should().Be(99);
        boundary.Invoke(5, static s => throw new InvalidOperationException($"state-fault-{s.ToString(CultureInfo.InvariantCulture)}"));
        Action rethrow = boundary.ThrowIfFaulted;
        rethrow.Should().Throw<InvalidOperationException>().WithMessage("state-fault-5");
    }

    [Fact]
    public async Task NativeCallbackShutdownCoordinator_CoversCountersValidationNotifyProgressAndRepeatedShutdownAsync()
    {
        var coordinator = new NativeCallbackShutdownCoordinator();
        coordinator.ActiveSubmissions.Should().Be(0);
        coordinator.ActiveCallbacks.Should().Be(0);
        coordinator.PendingOperations.Should().Be(0);

        Action nullManaged = () => coordinator.AddManagedRoot(root: null!);
        nullManaged.Should().Throw<ArgumentNullException>();
        Action nullDisposable = () => coordinator.AddDisposableRoot(root: null!);
        nullDisposable.Should().Throw<ArgumentNullException>();
        Action zeroDecrement = coordinator.DecrementPendingOperations;
        zeroDecrement.Should().Throw<InvalidOperationException>();
        Action badTimeout = () => _ = coordinator.Shutdown(TimeSpan.FromMilliseconds(-5));
        badTimeout.Should().Throw<ArgumentOutOfRangeException>();

        using (var sub = coordinator.TryEnterSubmission(out var subScope) ? subScope : default)
        {
            sub.IsActive.Should().BeTrue();
            coordinator.ActiveSubmissions.Should().Be(1);
        }

        coordinator.ActiveSubmissions.Should().Be(0);

        using (var cb = coordinator.TryEnterCallback(out var cbScope) ? cbScope : default)
        {
            cb.IsActive.Should().BeTrue();
            coordinator.ActiveCallbacks.Should().Be(1);
        }

        coordinator.ActiveCallbacks.Should().Be(0);

        coordinator.IncrementPendingOperations();
        coordinator.PendingOperations.Should().Be(1);
        coordinator.NotifyProgress();
        coordinator.DecrementPendingOperations();
        coordinator.PendingOperations.Should().Be(0);

        // Concurrent Shutdown joins an in-flight shutdown sequence and returns the cached result
        var enteredClose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var joinedStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var allowCloseFinish = new ManualResetEventSlim(initialState: false);
        var ct = Xunit.TestContext.Current.CancellationToken;

        var firstShutdown = Task.Factory.StartNew(
            () => coordinator.Shutdown(
                TimeSpan.FromSeconds(15),
                onNativeClose: () =>
                {
                    _ = enteredClose.TrySetResult(result: true);
                    _ = allowCloseFinish.Wait(TimeSpan.FromSeconds(15), ct);
                }),
            ct,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        (await enteredClose.Task).Should().BeTrue();

        var joinedShutdown = Task.Factory.StartNew(
            () =>
            {
                _ = joinedStarted.TrySetResult(result: true);
                return coordinator.Shutdown(TimeSpan.FromSeconds(15));
            },
            ct,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        (await joinedStarted.Task).Should().BeTrue();
        await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
        allowCloseFinish.Set();

        var r1 = await firstShutdown;
        var r2 = await joinedShutdown;
        r1.IsQuiesced.Should().BeTrue();
        r2.Should().BeSameAs(r1);

        // Subsequent Shutdown after completion returns cached result immediately
        coordinator.Shutdown(TimeSpan.FromSeconds(1)).Should().BeSameAs(r1);

        // Registering roots after quiescence throws
        Action lateManaged = () => coordinator.AddManagedRoot(new object());
        lateManaged.Should().Throw<InvalidOperationException>();
        Action lateDisposable = () => coordinator.AddDisposableRoot(new MemoryStream());
        lateDisposable.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void PeUnresolvedImport_ToString_FormatsAllThreeFailureKinds()
    {
        var missingModule = new PeUnresolvedImport
        {
            ImagePath = "app.dll",
            ModuleName = "dep.dll",
            Kind = PeUnresolvedImportKind.MissingModule,
            DescriptorIndex = 2,
            Win32ErrorCode = 126,
        };
        missingModule.ToString().Should().Be("[MISSING-DLL] app.dll -> desc[2] 'dep.dll' (err=126)");

        var missingOrdinal = new PeUnresolvedImport
        {
            ImagePath = "app.dll",
            ModuleName = "dep.dll",
            Kind = PeUnresolvedImportKind.MissingOrdinal,
            Ordinal = 42,
            DescriptorIndex = 1,
            IatRva = 0x2010u,
        };
        missingOrdinal.ToString().Should().Be("[MISSING-ORD] app.dll -> dep.dll!#42 (desc[1], iatRva=0x2010)");

        var missingSymbol = new PeUnresolvedImport
        {
            ImagePath = "app.dll",
            ModuleName = "dep.dll",
            Kind = PeUnresolvedImportKind.MissingSymbol,
            SymbolName = "DoWork",
            ImportByNameRva = 0x3000u,
            IatRva = 0x2020u,
        };
        missingSymbol.ToString().Should().Be("[MISSING-SYM] app.dll -> dep.dll!DoWork (ibnRva=0x3000, iatRva=0x2020)");
    }

    [Fact]
    public void NativeDirectoryStaging_CoversValidationSiblingResolutionAndSyncBranches()
    {
        var thisAssembly = typeof(NativeCallbackAndStagingTests).Assembly;

        Action nullAsm = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(anchorAssembly: null!, "native");
        nullAsm.Should().Throw<ArgumentNullException>();
        Action emptyRel = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(thisAssembly, " ");
        emptyRel.Should().Throw<ArgumentException>();
        Action nulRel = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(thisAssembly, "bad\0path");
        nulRel.Should().Throw<ArgumentException>();
        Action rootedRel = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(thisAssembly, Path.GetTempPath());
        rootedRel.Should().Throw<ArgumentException>();
        Action traversalRel = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(thisAssembly, "../escape");
        traversalRel.Should().Throw<ArgumentException>();

        var nonExistingPath = NativeDirectoryStaging.ResolveSiblingDirectory(
            thisAssembly,
            "definitely_missing_dir_xyz",
            requireExists: false);
        nonExistingPath.Should().EndWith("definitely_missing_dir_xyz");

        Action requireMissing = () => _ = NativeDirectoryStaging.ResolveSiblingDirectory(
            thisAssembly,
            "definitely_missing_dir_xyz",
            requireExists: true);
        requireMissing.Should().Throw<DirectoryNotFoundException>();

        // FormatWorkerDirectoryPath validation
        Action emptyBase = () => _ = NativeDirectoryStaging.FormatWorkerDirectoryPath(" ", workerIndex: 0);
        emptyBase.Should().Throw<ArgumentException>();
        Action badMax = () => _ = NativeDirectoryStaging.FormatWorkerDirectoryPath("base", workerIndex: 0, maxWorkerIndex: -1);
        badMax.Should().Throw<ArgumentOutOfRangeException>();
        Action badIndex = () => _ = NativeDirectoryStaging.FormatWorkerDirectoryPath("base", workerIndex: 100, maxWorkerIndex: 99);
        badIndex.Should().Throw<ArgumentOutOfRangeException>();
        var baseDir = Path.Combine("base", "workers");
        NativeDirectoryStaging.FormatWorkerDirectoryPath(baseDir + Path.DirectorySeparatorChar, workerIndex: 3)
            .Should().Be(baseDir + "_03");

        // SyncFileIfChanged & SyncDirectoryIfChanged validation and missing branches
        Action emptySrc = () => _ = NativeDirectoryStaging.SyncFileIfChanged(" ", "dest.bin");
        emptySrc.Should().Throw<ArgumentException>();
        Action emptyDst = () => _ = NativeDirectoryStaging.SyncFileIfChanged("src.bin", " ");
        emptyDst.Should().Throw<ArgumentException>();
        Action emptyDirSrc = () => _ = NativeDirectoryStaging.SyncDirectoryIfChanged(" ", "dest");
        emptyDirSrc.Should().Throw<ArgumentException>();
        Action emptyDirDst = () => _ = NativeDirectoryStaging.SyncDirectoryIfChanged("src", " ");
        emptyDirDst.Should().Throw<ArgumentException>();

        var tempRoot = Path.Combine(Path.GetTempPath(), "interop-staging-" + Guid.NewGuid().ToString("N"));
        try
        {
            var missingFile = Path.Combine(tempRoot, "missing.bin");
            var targetFile = Path.Combine(tempRoot, "sub", "target.bin");
            NativeDirectoryStaging.SyncFileIfChanged(missingFile, targetFile, skipIfMissing: true).Should().BeFalse();

            Action throwMissingFile = () => _ = NativeDirectoryStaging.SyncFileIfChanged(missingFile, targetFile, skipIfMissing: false);
            throwMissingFile.Should().Throw<FileNotFoundException>();

            Action throwMissingDir = () => _ = NativeDirectoryStaging.SyncDirectoryIfChanged(
                Path.Combine(tempRoot, "no-such-dir"),
                Path.Combine(tempRoot, "out"),
                skipIfMissing: false);
            throwMissingDir.Should().Throw<DirectoryNotFoundException>();
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public unsafe void NativeByteStringAnsiAndNativeUtf8Input_CoverSpanAndValidationBranches()
    {
        // NativeByteString.InvokeWithNullTerminatedAnsi action overload (null, small, large > stack limit)
        var actionLen = -1;
        NativeByteString.InvokeWithNullTerminatedAnsi(
            value: null,
            state: 0,
            (ptr, len, _) =>
            {
                ptr.Should().Be(IntPtr.Zero);
                actionLen = len;
            });
        actionLen.Should().Be(0);

        var largeAscii = new string('K', 512);
        NativeByteString.InvokeWithNullTerminatedAnsi(
            largeAscii,
            state: 0,
            (ptr, len, _) =>
            {
                ptr.Should().NotBe(IntPtr.Zero);
                actionLen = len;
            });
        actionLen.Should().Be(512);

        // NativeUtf8Input.WriteNullTerminated(string, byte[], int, int) validation branches
        var smallBuf = new byte[4];
        Action nullVal = () => _ = NativeUtf8Input.WriteNullTerminated(value: null!, smallBuf, 0, smallBuf.Length);
        nullVal.Should().Throw<ArgumentNullException>();
        Action nullDest = () => _ = NativeUtf8Input.WriteNullTerminated("a", destination: null!, 0, 1);
        nullDest.Should().Throw<ArgumentNullException>();
        Action badOffset = () => _ = NativeUtf8Input.WriteNullTerminated("a", smallBuf, -1, 2);
        badOffset.Should().Throw<ArgumentOutOfRangeException>();
        Action badCount = () => _ = NativeUtf8Input.WriteNullTerminated("a", smallBuf, 2, 10);
        badCount.Should().Throw<ArgumentOutOfRangeException>();
        Action tooSmall = () => _ = NativeUtf8Input.WriteNullTerminated("hello", smallBuf, 0, smallBuf.Length);
        tooSmall.Should().Throw<ArgumentOutOfRangeException>();

        // NativeUtf8Input.WriteNullTerminated(string, byte*, int) validation & valid call
        var nativeBuf = stackalloc byte[16];
        Action nullPtr = () => _ = NativeUtf8Input.WriteNullTerminated("hi", destination: null, 16);
        nullPtr.Should().Throw<ArgumentNullException>();
        Action negLen = () => _ = NativeUtf8Input.WriteNullTerminated("hi", nativeBuf, -1);
        negLen.Should().Throw<ArgumentOutOfRangeException>();
        Action tinyPtr = () => _ = NativeUtf8Input.WriteNullTerminated("hello", nativeBuf, 2);
        tinyPtr.Should().Throw<ArgumentOutOfRangeException>();
        NativeUtf8Input.WriteNullTerminated("hi", nativeBuf, 16).Should().Be(2);
        nativeBuf[2].Should().Be(0);

        Action nullAlloc = () => _ = NativeUtf8Input.AllocateNullTerminated(value: null!);
        nullAlloc.Should().Throw<ArgumentNullException>();

        var voidUtf8Len = -1;
        NativeUtf8Input.InvokeWithNullTerminated(
            value: null,
            state: 0,
            (ptr, len, _) =>
            {
                ptr.Should().Be(IntPtr.Zero);
                voidUtf8Len = len;
            });
        voidUtf8Len.Should().Be(0);

#if NET10_0_OR_GREATER
        // Span-based ANSI write and read helpers
        Span<byte> ansiOut = stackalloc byte[16];
        NativeByteString.WriteNullTerminatedAnsi("Hello".AsSpan(), ansiOut).Should().Be(5);
        ansiOut[5].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(ansiOut).Should().Be("Hello");

        Span<byte> ansiTrunc = stackalloc byte[4];
        NativeByteString.WriteNullTerminatedAnsi("ABCDEFGH".AsSpan(), ansiTrunc, truncate: true).Should().Be(3);
        ansiTrunc[3].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(ansiTrunc).Should().Be("ABC");

        Action ansiEmptyDest = () =>
        {
            Span<byte> empty = [];
            _ = NativeByteString.WriteNullTerminatedAnsi("A".AsSpan(), empty);
        };
        ansiEmptyDest.Should().Throw<ArgumentOutOfRangeException>();

        Action ansiOverflow = () =>
        {
            Span<byte> tiny = stackalloc byte[3];
            _ = NativeByteString.WriteNullTerminatedAnsi("ABCD".AsSpan(), tiny, truncate: false);
        };
        ansiOverflow.Should().Throw<ArgumentOutOfRangeException>();

        Action ansiNul = () =>
        {
            Span<byte> dst = stackalloc byte[16];
            _ = NativeByteString.WriteNullTerminatedAnsi("A\0B".AsSpan(), dst);
        };
        ansiNul.Should().Throw<ArgumentException>();

        // Span-based UTF-8 write and validation helpers
        Span<byte> utf8Out = stackalloc byte[16];
        NativeUtf8Input.WriteNullTerminated("żółć".AsSpan(), utf8Out).Should().Be(Encoding.UTF8.GetByteCount("żółć"));
        NativeUtf8Input.ValidateNoEmbeddedNull("clean".AsSpan());

        Action utf8SmallSpan = () =>
        {
            Span<byte> tiny = stackalloc byte[2];
            _ = NativeUtf8Input.WriteNullTerminated("hello".AsSpan(), tiny);
        };
        utf8SmallSpan.Should().Throw<ArgumentOutOfRangeException>();

        Action utf8NulSpan = () => NativeUtf8Input.ValidateNoEmbeddedNull("a\0b".AsSpan());
        utf8NulSpan.Should().Throw<ArgumentException>();
#endif
    }
}
