using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable S6640 // Tests verify unsafe pointer overloads of NativeUtf8Input, NativeByteString, and ScopedBStr.
#pragma warning disable SA1121

public sealed class UnmanagedV6RuntimeExtensionsTests : IDisposable
{
    private readonly NativeFixture _fixture = new();

    public void Dispose()
    {
        _fixture.Dispose();
    }

    [Fact]
    public void GeneratedExtendedApi_ResolvesDefaultAndAlternateExportNames()
    {
        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        using var altLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture_alt"));

        var api = new GeneratedDefaultAndAlternateNamesApi(primaryLibrary);
        var altApi = new GeneratedDefaultAndAlternateNamesApi(altLibrary);

        api.fixture_add(19, 23).Should().Be(42);
        altApi.fixture_add(19, 23).Should().Be(1042);

        api.AddViaAlternate(20, 22).Should().Be(42);
        altApi.AddViaAlternate(20, 22).Should().Be(1042);
        api.HasOptionalTagViaAlternate.Should().BeTrue();
        api.OptionalTagViaAlternate().Should().Be(4242);
        altApi.HasOptionalTagViaAlternate.Should().BeFalse();

        api.HasMissingOptionalWithAlternates.Should().BeFalse();
        Action callMissing = () => _ = api.MissingOptionalWithAlternates();
        callMissing.Should().Throw<EntryPointNotFoundException>()
            .WithMessage("*nonexistent_opt_b*")
            .WithMessage("*also_missing_opt*");
    }

    [Fact]
    public void GeneratedExtendedApi_ExercisesByRefOutInAndNativeUtf8Parameters()
    {
        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        var api = new GeneratedExtendedFixtureApi(primaryLibrary);

        var counter = 99;
        api.IncrementRef(ref counter);
        counter.Should().Be(100);

        api.GetAbiLayout(out var layout);
        layout.PointerSize.Should().Be((uint)IntPtr.Size);
        layout.PairSize.Should().BeGreaterThan(0U);

        var probe = new AbiProbeStruct
        {
            Tag = 7,
            Count = 1234,
            Ptr = (nint)0x1020,
            Length = 55,
            Generation = 0xAABBCCDDEEFF0011UL,
        };
        api.CheckAbiProbe(in probe, out var checksum).Should().Be(1);
        var expectedChecksum = ((ulong)probe.Tag)
            ^ (((ulong)(uint)probe.Count) << 8)
            ^ ((ulong)(nuint)probe.Ptr)
            ^ ((ulong)probe.Length * 31UL)
            ^ probe.Generation;
        checksum.Should().Be(expectedChecksum);

        api.Utf8StrLen(null).Should().Be(-1);
        api.Utf8StrLen(string.Empty).Should().Be(0);
        api.Utf8StrLen("hello-native").Should().Be(12);

        const string multibyte = "żółć 日本語 🚀";
        api.Utf8StrLen(multibyte).Should().Be(Encoding.UTF8.GetByteCount(multibyte));
        api.Utf8StrLen(new string('x', 512)).Should().Be(512);

        Action embeddedNul = () => _ = api.Utf8StrLen("ab\0cd");
        embeddedNul.Should().Throw<ArgumentException>();

        Action invalidSurrogate = () => _ = api.Utf8StrLen("\uD800");
        invalidSurrogate.Should().Throw<EncoderFallbackException>();
    }

    [Fact]
    public void GeneratedApi_SetLastError_CapturesOsLastErrorIntoManagedSlot()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        var kernel32Path = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        using var kernel32 = new UnmanagedLibrary(kernel32Path);
        var api = new GeneratedKernel32LastErrorApi(kernel32);

        api.SetLastErrorValue(12345U);
        Marshal.GetLastWin32Error().Should().Be(12345);
#if NET10_0_OR_GREATER
        Marshal.GetLastPInvokeError().Should().Be(12345);
#endif

        api.SetLastErrorValue(0U);
        Marshal.GetLastWin32Error().Should().Be(0);
    }

    [Fact]
    public void NativeRuntimeOwnership_EnforcesSingleOwnerIdempotencyLeasesAndPoisoning()
    {
        var gate = new NativeRuntimeOwnership("  wkhtmltox  ");
        gate.RuntimeName.Should().Be("wkhtmltox");
        gate.IsOwned.Should().BeFalse();
        gate.IsPoisoned.Should().BeFalse();
        gate.PoisonCause.Should().BeNull();
        new NativeRuntimeOwnership("   ").RuntimeName.Should().Be("native runtime");

        var ownerA = new object();
        var ownerB = new object();

        using (var lease = gate.AcquireLease(ownerA))
        {
            gate.IsOwned.Should().BeTrue();
            gate.IsOwnedBy(ownerA).Should().BeTrue();
            gate.IsOwnedBy(ownerB).Should().BeFalse();
            gate.IsOwnedBy(null).Should().BeFalse();

            gate.Acquire(ownerA);
            gate.TryAcquire(ownerA).Should().BeTrue();
            gate.TryAcquire(ownerB).Should().BeFalse();

            Action contend = () => gate.Acquire(ownerB);
            contend.Should().Throw<InvalidOperationException>().WithMessage("*wkhtmltox*");

            gate.Release(ownerB);
            gate.IsOwnedBy(ownerA).Should().BeTrue();

            lease.Dispose();
            gate.IsOwned.Should().BeFalse();
        }

        gate.TryAcquire(ownerB).Should().BeTrue();
        gate.Release(ownerB);

        var firstCause = new InvalidOperationException("init failed");
        gate.Poison(firstCause);
        gate.Poison(new InvalidOperationException("teardown failed"));

        gate.IsPoisoned.Should().BeTrue();
        gate.PoisonCause.Should().BeSameAs(firstCause);
        gate.TryAcquire(ownerA).Should().BeFalse();

        Action acquirePoisoned = () => gate.Acquire(ownerA);
        acquirePoisoned.Should().Throw<InvalidOperationException>()
            .WithMessage("*poisoned*")
            .Which.InnerException.Should().BeSameAs(firstCause);
    }

    [Fact]
    public void NativeCleanup_PreservesPrimaryAndAllCleanupFailures()
    {
        var failures = new List<Exception>();
        NativeCleanup.Attempt(() => { }, failures).Should().BeTrue();
        failures.Should().BeEmpty();
        NativeCleanup.ThrowIfFailed(failures);

        var primary = new InvalidOperationException("primary boom");
        Action rethrowPrimary = () => NativeCleanup.ThrowIfFailed(failures, primary);
        rethrowPrimary.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(primary);

        var clean1 = new IOException("cleanup 1");
        var clean2 = new ObjectDisposedException("cleanup 2");
        NativeCleanup.Attempt(() => throw clean1, failures).Should().BeFalse();
        NativeCleanup.Attempt(() => throw clean2, failures).Should().BeFalse();
        failures.Should().HaveCount(2);

        Action throwCleanupOnly = () => NativeCleanup.ThrowIfFailed(failures);
        throwCleanupOnly.Should().Throw<AggregateException>().Which.InnerExceptions.Should().Equal(clean1, clean2);

        Action throwRollback = () => NativeCleanup.ThrowIfFailed(failures, primary, "custom rollback");
        var aggRollback = throwRollback.Should().Throw<AggregateException>().Which;
        aggRollback.Message.Should().Contain("custom rollback");
        aggRollback.InnerExceptions.Should().Equal(primary, clean1, clean2);
    }

    [Fact]
    public void ProcessPinnedLibrary_LoadsOnceAcceptsEquivalentCanonicalPathAndRejectsConflicts()
    {
        var pinned = new ProcessPinnedLibrary<GeneratedFixtureApi>();
        pinned.IsLoaded.Should().BeFalse();
        pinned.LoadedPath.Should().BeNull();
        pinned.Binding.Should().BeNull();
        pinned.Library.Should().BeNull();
        pinned.TryGetBinding(out _).Should().BeFalse();

        // Use permanent native output path since ProcessPinnedLibrary intentionally retains the DLL for the process lifetime.
        var primaryPath = GetPermanentNativeFixturePath("fixture");
        var altPath = GetPermanentNativeFixturePath("fixture_alt");

        Action nullBinder = () => _ = pinned.GetOrLoad(primaryPath, null!);
        nullBinder.Should().Throw<ArgumentNullException>();

        Action nullResultBinder = () => _ = pinned.GetOrLoad(primaryPath, _ => null!);
        nullResultBinder.Should().Throw<InvalidOperationException>();
        pinned.IsLoaded.Should().BeFalse();

        var binderCalls = 0;
        var api1 = pinned.GetOrLoad(
            primaryPath,
            lib =>
            {
                binderCalls++;
                return new GeneratedFixtureApi(lib);
            });

        binderCalls.Should().Be(1);
        pinned.IsLoaded.Should().BeTrue();
        pinned.Binding.Should().BeSameAs(api1);
        pinned.Library.Should().NotBeNull();
        pinned.TryGetBinding(out var cached).Should().BeTrue();
        cached.Should().BeSameAs(api1);
        api1.Add(10, 32).Should().Be(42);

        var uncanonicalPath = Path.Combine(Path.GetDirectoryName(primaryPath)!, ".", Path.GetFileName(primaryPath));
        var api2 = pinned.GetOrLoad(uncanonicalPath, lib => new GeneratedFixtureApi(lib));
        api2.Should().BeSameAs(api1);

        Action conflicting = () => _ = pinned.GetOrLoad(altPath, lib => new GeneratedFixtureApi(lib));
        conflicting.Should().Throw<InvalidOperationException>().WithMessage("*already bound*");
    }

    [Fact]
    public void ProcessPinnedLibrary_NonGenericWrapper_CachesProcessLifetimeUnmanagedLibrary()
    {
        var primaryPath = GetPermanentNativeFixturePath("fixture");
        var uncanonicalPath = Path.Combine(Path.GetDirectoryName(primaryPath)!, ".", Path.GetFileName(primaryPath));
        var rawPinned = new ProcessPinnedLibrary();

#pragma warning disable IDISP001 // ProcessPinnedLibrary intentionally owns the process-lifetime UnmanagedLibrary.
        var lib1 = rawPinned.GetOrLoad(primaryPath);
        var lib2 = rawPinned.GetOrLoad(uncanonicalPath);
#pragma warning restore IDISP001

        lib2.Should().BeSameAs(lib1);
        rawPinned.IsLoaded.Should().BeTrue();
        rawPinned.Library.Should().BeSameAs(lib1);
    }

    [Fact]
    public unsafe void NativeUtf8Input_WriteNullTerminatedPointerAndPairHelpers_WorkForStackAndPooledInputs()
    {
        var smallBuf = stackalloc byte[32];
        var written = NativeUtf8Input.WriteNullTerminated("żółć", smallBuf, 32);
        written.Should().Be(Encoding.UTF8.GetByteCount("żółć"));
        smallBuf[written].Should().Be(0);

        Action tooSmall = () =>
        {
            var tiny = stackalloc byte[2];
            _ = NativeUtf8Input.WriteNullTerminated("hello", tiny, 2);
        };
        tooSmall.Should().Throw<ArgumentOutOfRangeException>();

        var largeSecond = new string('B', 400);
        var result = NativeUtf8Input.InvokeWithNullTerminated(
            "key.name",
            largeSecond,
            state: 7,
            static (p1, l1, p2, l2, s) =>
            {
                var first = NativeUtf8View.FromPointer(p1, (nuint)l1).ToManagedString();
                var second = NativeUtf8View.FromPointer(p2, (nuint)l2).ToManagedString();
                return (first, second, s);
            });
        result.first.Should().Be("key.name");
        result.second.Should().Be(largeSecond);
        result.s.Should().Be(7);

        var observedNull = false;
        NativeUtf8Input.InvokeWithNullTerminated(
            null,
            string.Empty,
            state: 0,
            (p1, l1, p2, l2, _) =>
            {
                observedNull = p1 == 0 && l1 == 0 && p2 != 0 && l2 == 0 && *(byte*)p2 == 0;
            });
        observedNull.Should().BeTrue();
    }

    [Fact]
    public unsafe void NativeByteString_ScopedAsciiAndLatin1Helpers_ValidateEncodeAndPinCorrectly()
    {
        var asciiLarge = new string('A', 320);
        var asciiResult = NativeByteString.InvokeWithNullTerminatedAscii(
            asciiLarge,
            0,
            static (ptr, len, _) =>
            {
                var bytes = (byte*)ptr;
                bytes[0].Should().Be((byte)'A');
                bytes[319].Should().Be((byte)'A');
                bytes[320].Should().Be(0);
                return len;
            });
        asciiResult.Should().Be(320);

        NativeByteString.InvokeWithNullTerminatedAscii(
            null,
            0,
            static (ptr, len, _) =>
            {
                ptr.Should().Be((nint)0);
                len.Should().Be(0);
            });

        Action nonAscii = () => NativeByteString.InvokeWithNullTerminatedAscii("café", 0, static (_, _, _) => 0);
        nonAscii.Should().Throw<ArgumentException>();

        var latin1Result = NativeByteString.InvokeWithNullTerminatedLatin1(
            "café",
            0,
            static (ptr, len, _) =>
            {
                var bytes = (byte*)ptr;
                len.Should().Be(4);
                bytes[3].Should().Be(0xE9);
                bytes[4].Should().Be(0);
                return bytes[3];
            });
        latin1Result.Should().Be(0xE9);

        Action nonLatin1 = () => NativeByteString.InvokeWithNullTerminatedLatin1("żółć", 0, static (_, _, _) => 0);
        nonLatin1.Should().Throw<ArgumentException>();
    }

    [Fact]
    public unsafe void NativeByteString_ScopedUtf16Helpers_PinInPlaceAndRejectEmbeddedNul()
    {
        const string unicode = "żółć 日本語 🚀";
        var utf16RoundTrip = NativeByteString.InvokeWithNullTerminatedUtf16(
            unicode,
            0,
            static (ptr, len, _) =>
            {
                var chars = (char*)ptr;
                chars[len].Should().Be('\0');
                return new string(chars, 0, len);
            });
        utf16RoundTrip.Should().Be(unicode);

        NativeByteString.InvokeWithNullTerminatedUtf16(
            null,
            0,
            static (ptr, len, _) =>
            {
                ptr.Should().Be((nint)0);
                len.Should().Be(0);
            });

        Action utf16EmbeddedNul = () => NativeByteString.InvokeWithNullTerminatedUtf16("a\0b", 0, static (_, _, _) => 0);
        utf16EmbeddedNul.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ScopedBStr_AllocatesRoundTripsAttachesDetachesAndDisposesCleanly()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        using (var nullBstr = ScopedBStr.FromManaged(null))
        {
            nullBstr.IsNull.Should().BeTrue();
            nullBstr.Pointer.Should().Be((nint)0);
            nullBstr.ToManagedString().Should().BeNull();
        }

        const string sample = "żółć 日本語 🚀";
        using (var bstr = ScopedBStr.FromManaged(sample))
        {
            bstr.IsNull.Should().BeFalse();
            bstr.Pointer.Should().NotBe((nint)0);
            bstr.ToManagedString().Should().Be(sample);
            bstr.Dispose();
            bstr.IsNull.Should().BeTrue();
            bstr.Pointer.Should().Be((nint)0);
        }

        nint detached;
        using (var detachable = ScopedBStr.FromManaged("transferred"))
        {
            detached = detachable.Detach();
            detachable.IsNull.Should().BeTrue();
            detachable.Pointer.Should().Be((nint)0);
        }

        using (var reattached = ScopedBStr.Attach(detached))
        {
            reattached.ToManagedString().Should().Be("transferred");
        }
    }

    private string GetPermanentNativeFixturePath(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "native", Path.GetFileName(_fixture.GetPath(name)));
    }
}
