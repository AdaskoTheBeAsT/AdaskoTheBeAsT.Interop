using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable S6640 // Tests verify unsafe pointer overloads of NativeUtf8View against native C exports.

[Trait("Category", "Native")]
public class NativeUtf8ViewAndInputTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint StaticLiteralDelegate(
        int kind,
        out nuint length);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Utf8StrlenDelegate(nint str);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint Utf8Fnv1aDelegate(
        nint data,
        nuint length);

    [Fact]
    public void NativeUtf8View_NullVsEmptyEquality_AndSequenceEqualSemantics()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var getLiteral = library.GetUnmanagedFunction<StaticLiteralDelegate>("fixture_utf8_static_literal")!;

        var nullPtr = getLiteral(0, out var nullLen);
        var emptyPtr = getLiteral(1, out var emptyLen);

        var nullView = NativeUtf8View.FromPointer(nullPtr, nullLen);
        var emptyView = NativeUtf8View.FromPointer(emptyPtr, emptyLen);

        nullView.IsNull.Should().BeTrue();
        nullView.IsEmpty.Should().BeTrue();
        nullView.Length.Should().Be(0);
        nullView.ToStringOrNull().Should().BeNull();
        nullView.ToManagedString().Should().Be(string.Empty);
        nullView.ToArray().Should().BeEmpty();

        emptyView.IsNull.Should().BeFalse();
        emptyView.IsEmpty.Should().BeTrue();
        emptyView.Length.Should().Be(0);
        emptyView.ToStringOrNull().Should().Be(string.Empty);
        emptyView.ToManagedString().Should().Be(string.Empty);
        emptyView.ToArray().Should().BeEmpty();

        // Equality distinguishes null from non-null empty
        (nullView == NativeUtf8View.Null).Should().BeTrue();
        (emptyView == NativeUtf8View.FromPointer(emptyPtr, 0)).Should().BeTrue();
        (nullView == emptyView).Should().BeFalse();
        (nullView != emptyView).Should().BeTrue();
        nullView.Equals(emptyView).Should().BeFalse();
        nullView.GetHashCode().Should().NotBe(emptyView.GetHashCode());

        // SequenceEqual compares byte content only
        nullView.SequenceEqual(Array.Empty<byte>()).Should().BeTrue();
        emptyView.SequenceEqual(Array.Empty<byte>()).Should().BeTrue();
#if NET10_0_OR_GREATER
        nullView.SequenceEqual(ReadOnlySpan<byte>.Empty).Should().BeTrue();
        emptyView.SequenceEqual(ReadOnlySpan<byte>.Empty).Should().BeTrue();
#endif
    }

    [Fact]
    public unsafe void NativeUtf8View_AsciiMultibyteAndZeroAllocComparisons()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var getLiteral = library.GetUnmanagedFunction<StaticLiteralDelegate>("fixture_utf8_static_literal")!;

        var asciiPtr = getLiteral(2, out var asciiLen);
        var asciiView = NativeUtf8View.FromPointer((byte*)asciiPtr, asciiLen);
        asciiView.ToStringOrNull().Should().Be("hello-native");
        asciiView.SequenceEqual(Encoding.UTF8.GetBytes("hello-native")).Should().BeTrue();

        var multibytePtr = getLiteral(3, out var multibyteLen);
        const string expectedText = "żółć 日本語 🚀";
        var expectedBytes = Encoding.UTF8.GetBytes(expectedText);
        var multibyteView = NativeUtf8View.FromPointer(multibytePtr, multibyteLen);
        multibyteView.Length.Should().Be(expectedBytes.Length);
        multibyteView.SequenceEqual(expectedBytes).Should().BeTrue();
        multibyteView.ToStringOrNull().Should().Be(expectedText);
        multibyteView.ToArray().Should().Equal(expectedBytes);

        var scannedTrusted = NativeUtf8View.FromTrustedNullTerminated(multibytePtr);
        (scannedTrusted == multibyteView).Should().BeTrue();

        var scannedBounded = NativeUtf8View.FromNullTerminated(multibytePtr, expectedBytes.Length);
        (scannedBounded == multibyteView).Should().BeTrue();

#if NET10_0_OR_GREATER
        Span<byte> copyTarget = stackalloc byte[expectedBytes.Length];
        multibyteView.CopyTo(copyTarget);
        copyTarget.SequenceEqual(expectedBytes).Should().BeTrue();

        Span<byte> tooSmall = stackalloc byte[2];
        multibyteView.TryCopyTo(tooSmall).Should().BeFalse();

        // Warm up, then confirm zero managed allocations during view equality & SequenceEqual
        _ = multibyteView.SequenceEqual(expectedBytes.AsSpan());
        _ = multibyteView.Equals(scannedBounded);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var eq1 = multibyteView.SequenceEqual(expectedBytes.AsSpan());
        var eq2 = multibyteView.Equals(scannedBounded);
        var after = GC.GetAllocatedBytesForCurrentThread();
        eq1.Should().BeTrue();
        eq2.Should().BeTrue();
        (after - before).Should().Be(0);
#endif
    }

    [Fact]
    public void NativeUtf8View_InvalidSequencesAndBoundedScanValidation()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var getLiteral = library.GetUnmanagedFunction<StaticLiteralDelegate>("fixture_utf8_static_literal")!;

        var asciiPtr = getLiteral(2, out _);
        var invalidPtr = getLiteral(4, out var invalidLen);
        var invalidView = NativeUtf8View.FromPointer(invalidPtr, invalidLen);
        Action strictDecode = () => _ = NativeUtf8View.FromPointer(invalidPtr, invalidLen).ToStringOrNull(throwOnInvalidBytes: true);
        strictDecode.Should().Throw<DecoderFallbackException>();

        var lenientText = invalidView.ToStringOrNull(throwOnInvalidBytes: false);
        lenientText.Should().NotBeNull();
        lenientText.Should().Contain("\uFFFD");

        var unterminatedPtr = getLiteral(5, out _);
        Action exceededScan = () => _ = NativeUtf8View.FromNullTerminated(unterminatedPtr, maxScanBytes: 4);
        exceededScan.Should().Throw<InvalidDataException>();

        Action negativeScan = () => _ = NativeUtf8View.FromNullTerminated(asciiPtr, maxScanBytes: -1);
        negativeScan.Should().Throw<ArgumentOutOfRangeException>();

        Action nullWithLength = () => _ = NativeUtf8View.FromPointer(0, 1);
        nullWithLength.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void NativeUtf8Input_InvokeWithNullTerminated_RoundtripsNullEmptySmallAndLargeStrings()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var nativeStrlen = library.GetUnmanagedFunction<Utf8StrlenDelegate>("fixture_utf8_strlen")!;
        var nativeFnv1a = library.GetUnmanagedFunction<Utf8Fnv1aDelegate>("fixture_utf8_fnv1a")!;

        NativeUtf8Input.InvokeWithNullTerminated(
            null,
            nativeStrlen,
            static (ptr, len, fn) =>
            {
                ptr.Should().Be((nint)0);
                len.Should().Be(0);
                return fn.Invoke(ptr);
            }).Should().Be(-1);

        NativeUtf8Input.InvokeWithNullTerminated(
            string.Empty,
            nativeStrlen,
            static (ptr, len, fn) =>
            {
                ptr.Should().NotBe((nint)0);
                len.Should().Be(0);
                return fn.Invoke(ptr);
            }).Should().Be(0);

        const string small = "żółć 日本語 🚀";
        var smallExpectedLen = Encoding.UTF8.GetByteCount(small);
        NativeUtf8Input.InvokeWithNullTerminated(
            small,
            (Strlen: nativeStrlen, Fnv1a: nativeFnv1a),
            static (ptr, len, ctx) =>
            {
                ctx.Strlen(ptr).Should().Be(len);
                var hashFromNative = ctx.Fnv1a(ptr, (nuint)len);
                var hashFromView = unchecked((uint)NativeUtf8View.FromPointer(ptr, len).GetHashCode());
                hashFromNative.Should().Be(hashFromView);
                return len;
            }).Should().Be(smallExpectedLen);

        var large = new string('ą', 300);
        var largeExpectedLen = Encoding.UTF8.GetByteCount(large);
        largeExpectedLen.Should().BeGreaterThan(NativeUtf8Input.DefaultStackBufferByteLimit);

        NativeUtf8Input.InvokeWithNullTerminated(
            large,
            nativeStrlen,
            static (ptr, len, fn) =>
            {
                fn.Invoke(ptr).Should().Be(len);
                return len;
            }).Should().Be(largeExpectedLen);
    }

    [Fact]
    public void NativeUtf8Input_AllocateAndRentHelpers_RoundtripWithNativeC()
    {
        using var fixture = new NativeFixture();
        using var library = new UnmanagedLibrary(fixture.LibraryPath);
        var nativeStrlen = library.GetUnmanagedFunction<Utf8StrlenDelegate>("fixture_utf8_strlen")!;

        const string small = "żółć 日本語 🚀";
        var smallExpectedLen = Encoding.UTF8.GetByteCount(small);

        using var owned = NativeUtf8Input.AllocateNullTerminated(small);
        owned.ByteLength.Should().Be(smallExpectedLen + 1);
        using (var lease = owned.AcquirePointerLease())
        {
            nativeStrlen(lease.Pointer).Should().Be(smallExpectedLen);
            NativeUtf8View.FromTrustedNullTerminated(lease.Pointer).ToStringOrNull().Should().Be(small);
        }

#if NET10_0_OR_GREATER
        var large = new string('ą', 300);
        var largeExpectedLen = Encoding.UTF8.GetByteCount(large);
        Span<byte> stackBuf = stackalloc byte[32];

        using (var smallScope = NativeUtf8Input.RentNullTerminated("abc", stackBuf))
        {
            smallScope.IsNull.Should().BeFalse();
            smallScope.IsPooled.Should().BeFalse();
            smallScope.PayloadLength.Should().Be(3);
            smallScope.NullTerminatedBytes.Length.Should().Be(4);
            smallScope.NullTerminatedBytes[3].Should().Be(0);
        }

        using (var pooledScope = NativeUtf8Input.RentNullTerminated(large, stackBuf))
        {
            pooledScope.IsNull.Should().BeFalse();
            pooledScope.IsPooled.Should().BeTrue();
            pooledScope.PayloadLength.Should().Be(largeExpectedLen);
            pooledScope.NullTerminatedBytes[largeExpectedLen].Should().Be(0);
        }

        using (var nullScope = NativeUtf8Input.RentNullTerminated(null, stackBuf))
        {
            nullScope.IsNull.Should().BeTrue();
            nullScope.IsPooled.Should().BeFalse();
            nullScope.NullTerminatedBytes.IsEmpty.Should().BeTrue();
        }
#endif
    }

    [Fact]
    public void NativeUtf8Input_RejectsEmbeddedNulInvalidSurrogatesAndUndersizedBuffers()
    {
        Action embeddedCount = () => _ = NativeUtf8Input.GetNullTerminatedByteCount("hello\0world");
        Action embeddedInvoke = () => NativeUtf8Input.InvokeWithNullTerminated("a\0b", 0, static (_, _, _) => { });
        Action embeddedAlloc = () =>
        {
            using var allocated = NativeUtf8Input.AllocateNullTerminated("x\0y");
            _ = allocated.ByteLength;
        };

        embeddedCount.Should().Throw<ArgumentException>();
        embeddedInvoke.Should().Throw<ArgumentException>();
        embeddedAlloc.Should().Throw<ArgumentException>();

        const string loneSurrogate = "\uD800";
        Action invalidSurrogate = () => _ = NativeUtf8Input.GetNullTerminatedByteCount(loneSurrogate);
        invalidSurrogate.Should().Throw<EncoderFallbackException>();

        var dest = new byte[4];
        var written = NativeUtf8Input.WriteNullTerminated("abc", dest, 0, dest.Length);
        written.Should().Be(3);
        dest[3].Should().Be(0);

        Action undersized = () => _ = NativeUtf8Input.WriteNullTerminated("abcd", dest, 0, dest.Length);
        undersized.Should().Throw<ArgumentOutOfRangeException>();

        var large = new string('x', 512);
        Action throwingCallback = () => NativeUtf8Input.InvokeWithNullTerminated(
            large,
            0,
            static (_, _, _) => throw new InvalidOperationException("boom"));
        throwingCallback.Should().Throw<InvalidOperationException>().WithMessage("boom");
    }
}
