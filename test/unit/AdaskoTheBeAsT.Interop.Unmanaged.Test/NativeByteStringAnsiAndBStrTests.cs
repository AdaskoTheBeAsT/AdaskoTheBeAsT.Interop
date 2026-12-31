using System;
using System.Runtime.InteropServices;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

public sealed class NativeByteStringAnsiAndBStrTests
{
    [Fact]
    public void WriteAndReadNullTerminatedAnsi_RoundTripsAsciiEmptyTruncatesAndValidates()
    {
        var buf = new byte[16];
        NativeByteString.WriteNullTerminatedAnsi("Hello-123", buf, 0, buf.Length).Should().Be(9);
        buf[9].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(buf, 0, buf.Length).Should().Be("Hello-123");

        NativeByteString.WriteNullTerminatedAnsi(string.Empty, buf, 0, buf.Length).Should().Be(0);
        buf[0].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(buf, 0, buf.Length).Should().Be(string.Empty);

        var truncBuf = new byte[5];
        NativeByteString.WriteNullTerminatedAnsi("ABCDEFGH", truncBuf, 0, truncBuf.Length, truncate: true).Should().Be(4);
        truncBuf[4].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(truncBuf, 0, truncBuf.Length).Should().Be("ABCD");

        Action overflow = () => NativeByteString.WriteNullTerminatedAnsi("ABCDEFGH", truncBuf, 0, truncBuf.Length, truncate: false);
        overflow.Should().Throw<ArgumentOutOfRangeException>();

        Action embeddedNul = () => NativeByteString.WriteNullTerminatedAnsi("AB\0CD", buf, 0, buf.Length);
        embeddedNul.Should().Throw<ArgumentException>();

        Action validateNul = () => NativeByteString.ValidateNoEmbeddedNull("A\0B");
        validateNul.Should().Throw<ArgumentException>();
        NativeByteString.ValidateNoEmbeddedNull(null);
        NativeByteString.ValidateNoEmbeddedNull("clean");
    }

    [Fact]
    public void AnsiEncoding_MatchesActiveWindowsCodePageAndStrictnessRules()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        var acp = WindowsNativeMethods.GetACP();
        if (acp == WindowsNativeMethods.CodePageUtf8)
        {
            return;
        }

        // Characters supported by the active Windows ANSI codepage (e.g. Polish CP1250 or Western CP1252)
        // must round-trip losslessly, while unmappable characters (emoji) must fail in strict mode and
        // succeed via default fallback when strict: false.
        var sample = acp == 1250 ? "Łukasz_żółć" : "Cafe_123";
        var count = NativeByteString.GetNullTerminatedAnsiByteCount(sample);
        var buf = new byte[count];
        var written = NativeByteString.WriteNullTerminatedAnsi(sample, buf, 0, buf.Length);
        written.Should().Be(count - 1);
        buf[written].Should().Be(0);
        NativeByteString.ReadNullTerminatedAnsi(buf, 0, buf.Length).Should().Be(sample);

        Action strictUnmappable = () => _ = NativeByteString.GetNullTerminatedAnsiByteCount("Hello 😀", strict: true);
        strictUnmappable.Should().Throw<EncoderFallbackException>();

        var lossyCount = NativeByteString.GetNullTerminatedAnsiByteCount("Hello 😀", strict: false);
        lossyCount.Should().BeGreaterThan(6);
        var lossyBuf = new byte[lossyCount];
        NativeByteString.WriteNullTerminatedAnsi("Hello 😀", lossyBuf, 0, lossyBuf.Length, truncate: false, strict: false)
            .Should().Be(lossyCount - 1);
    }

    [Fact]
    public void InvokeWithNullTerminatedAnsi_HandlesNullEmptyStackAndLargeInputs()
    {
        var nullResult = NativeByteString.InvokeWithNullTerminatedAnsi(
            null,
            state: 7,
            static (ptr, len, s) => (ptr, len, s));
        nullResult.ptr.Should().Be(IntPtr.Zero);
        nullResult.len.Should().Be(0);
        nullResult.s.Should().Be(7);

        var emptyResult = NativeByteString.InvokeWithNullTerminatedAnsi(
            string.Empty,
            state: 0,
            static (ptr, len, _) => (NonZero: ptr != 0, FirstByte: Marshal.ReadByte(ptr), len));
        emptyResult.NonZero.Should().BeTrue();
        emptyResult.FirstByte.Should().Be(0);
        emptyResult.len.Should().Be(0);

        var large = new string('X', 512);
        var echoed = NativeByteString.InvokeWithNullTerminatedAnsi(
            large,
            state: 0,
            static (ptr, len, _) => (Text: NativeByteString.ReadNullTerminatedAnsi(ptr), len));
        echoed.len.Should().Be(512);
        echoed.Text.Should().Be(large);

        var actionSawLength = -1;
        NativeByteString.InvokeWithNullTerminatedAnsi(
            "abc",
            state: 0,
            (_, len, _) => actionSawLength = len);
        actionSawLength.Should().Be(3);
    }

    [Fact]
    public void ReadNullTerminatedUtf16_UInt16Buffers_DecodeUntilFirstZero()
    {
        var units = new ushort[] { 'H', 'i', '!', 0, 'X', 'Y' };
        NativeByteString.ReadNullTerminatedUtf16(units, 0, units.Length).Should().Be("Hi!");
        NativeByteString.ReadNullTerminatedUtf16(units, 1, 2).Should().Be("i!");
        NativeByteString.ReadNullTerminatedUtf16(units, 3, 2).Should().Be(string.Empty);

#if NET10_0_OR_GREATER
        NativeByteString.ReadNullTerminatedUtf16((ReadOnlySpan<ushort>)units).Should().Be("Hi!");
        NativeByteString.ReadNullTerminatedUtf16(units.AsSpan(4, 2)).Should().Be("XY");

        Span<byte> stackBuf = stackalloc byte[32];
        using (var nullScope = NativeByteString.RentNullTerminatedAnsi(null, stackBuf))
        {
            nullScope.IsNull.Should().BeTrue();
            nullScope.IsPooled.Should().BeFalse();
            nullScope.NullTerminatedBytes.IsEmpty.Should().BeTrue();
        }

        using (var smallScope = NativeByteString.RentNullTerminatedAnsi("hello", stackBuf))
        {
            smallScope.IsNull.Should().BeFalse();
            smallScope.IsPooled.Should().BeFalse();
            smallScope.PayloadLength.Should().Be(5);
            smallScope.NullTerminatedBytes[5].Should().Be(0);
            NativeByteString.ReadNullTerminatedAnsi(smallScope.NullTerminatedBytes).Should().Be("hello");
        }

        var largeText = new string('Z', 64);
        using (var pooledScope = NativeByteString.RentNullTerminatedAnsi(largeText, stackBuf))
        {
            pooledScope.IsNull.Should().BeFalse();
            pooledScope.IsPooled.Should().BeTrue();
            pooledScope.PayloadLength.Should().Be(64);
            NativeByteString.ReadNullTerminatedAnsi(pooledScope.NullTerminatedBytes).Should().Be(largeText);
            pooledScope.Dispose();
            pooledScope.IsPooled.Should().BeFalse();
        }
#endif
    }

    [Fact]
    public void ScopedAnsiBStr_RoundTripsNullEmptySmallLargeAttachAndDetachOnWindows()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        using (var nullBstr = ScopedAnsiBStr.FromManaged(null))
        {
            nullBstr.IsNull.Should().BeTrue();
            nullBstr.Pointer.Should().Be(IntPtr.Zero);
            nullBstr.ByteLength.Should().Be(0);
            nullBstr.ToManagedString().Should().BeNull();
        }

        using (var emptyBstr = ScopedAnsiBStr.FromManaged(string.Empty))
        {
            emptyBstr.IsNull.Should().BeFalse();
            emptyBstr.ByteLength.Should().Be(0);
            emptyBstr.ToManagedString().Should().Be(string.Empty);
        }

        var acp = WindowsNativeMethods.GetACP();
        var text = acp == 1250 ? @"C:\Dane\Łukasz\fan.xml" : @"C:\Data\Cafe\fan.xml";
        using (var smallBstr = ScopedAnsiBStr.FromManaged(text))
        {
            smallBstr.IsNull.Should().BeFalse();
            smallBstr.ByteLength.Should().BeGreaterThan(0);
            smallBstr.ToManagedString().Should().Be(text);
            Marshal.PtrToStringAnsi(smallBstr.Pointer, smallBstr.ByteLength).Should().Be(text);
        }

        var large = new string('A', 400);
        nint detached;
        using (var largeBstr = ScopedAnsiBStr.FromManaged(large))
        {
            largeBstr.ByteLength.Should().Be(400);
            largeBstr.ToManagedString().Should().Be(large);
            detached = largeBstr.Detach();
            largeBstr.IsNull.Should().BeTrue();
        }

        detached.Should().NotBe(IntPtr.Zero);
        using (var reattached = ScopedAnsiBStr.Attach(detached))
        {
            reattached.ToManagedString().Should().Be(large);
            reattached.Dispose();
            reattached.IsNull.Should().BeTrue();
        }
    }

    [Fact]
    public void ScopedAnsiBStr_EnforcesStrictUnmappableRejectionAndLossyFallback()
    {
        if (!TestHelpers.IsWindows()
            || WindowsNativeMethods.GetACP() == WindowsNativeMethods.CodePageUtf8)
        {
            return;
        }

        Action strictFail = () =>
        {
            using var _ = ScopedAnsiBStr.FromManaged("Bad 😀", strict: true);
        };
        strictFail.Should().Throw<EncoderFallbackException>();

        using var lossy = ScopedAnsiBStr.FromManaged("Ok 😀", strict: false);
        lossy.IsNull.Should().BeFalse();
        lossy.ToManagedString().Should().StartWith("Ok ");
    }

    [Fact]
    public void GeneratedKernel32StringApi_MarshalsNativeUtf16NativeAnsiAndCLongAtRuntime()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        using var kernel32 = new UnmanagedLibrary("kernel32.dll");
        var api = new GeneratedKernel32StringApi(kernel32);

        api.StrLenWide(null).Should().Be(0);
        api.StrLenWide(string.Empty).Should().Be(0);
        api.StrLenWide("Hello, 世界!").Should().Be(10);
        api.GetModuleHandleWide("kernel32.dll").Should().NotBe(IntPtr.Zero);

        api.StrLenAnsi(null).Should().Be(0);
        api.StrLenAnsi(string.Empty).Should().Be(0);
        api.StrLenAnsi("Hello, ANSI!").Should().Be(12);
        api.GetModuleHandleAnsi("kernel32.dll").Should().NotBe(IntPtr.Zero);

        Action wideEmbeddedNull = () => _ = api.StrLenWide("ab\0cd");
        wideEmbeddedNull.Should().Throw<ArgumentException>();

        Action ansiEmbeddedNull = () => _ = api.StrLenAnsi("ab\0cd");
        ansiEmbeddedNull.Should().Throw<ArgumentException>();

        if (WindowsNativeMethods.GetACP() != WindowsNativeMethods.CodePageUtf8)
        {
            Action strictReject = () => _ = api.StrLenAnsi("Hello 😀");
            strictReject.Should().Throw<EncoderFallbackException>();

            api.StrLenAnsiLossy("Hello 😀").Should().BeGreaterThan(6);
        }

#if NET10_0_OR_GREATER
        var clongApi = new GeneratedKernel32CLongApi(kernel32);
        clongApi.StrLenAnsiCLong("Hello, CLong!").Value.Should().Be(13);
#endif
    }
}
