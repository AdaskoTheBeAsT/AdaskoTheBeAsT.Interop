using System;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

public class NativeByteStringV6Tests
{
    [Fact]
    public void WriteNullTerminatedAscii_TruncatingOverload_TruncatesAndZeroPads()
    {
        var buf = new byte[6];
        for (var i = 0; i < buf.Length; i++)
        {
            buf[i] = 0xAA;
        }

        var written = NativeByteString.WriteNullTerminatedAscii("ABCDEFGH", buf, 1, 4, truncate: true);
        written.Should().Be(3);
        buf[0].Should().Be(0xAA);
        buf[4].Should().Be(0);
        buf[5].Should().Be(0xAA);
        NativeByteString.ReadNullTerminatedAscii(buf, 1, 4).Should().Be("ABC");

        Action nonTrunc = () => NativeByteString.WriteNullTerminatedAscii("ABCDEFGH", buf, 1, 4, truncate: false);
        nonTrunc.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void WriteNullTerminatedLatin1_RoundTripsTruncatesAndRejectsAboveFF()
    {
        var buf = new byte[8];
        var written = NativeByteString.WriteNullTerminatedLatin1("Café", buf, 0, buf.Length);
        written.Should().Be(4);
        buf[3].Should().Be(0xE9);
        buf[4].Should().Be(0);
        NativeByteString.ReadNullTerminatedLatin1(buf, 0, buf.Length).Should().Be("Café");

        var truncWritten = NativeByteString.WriteNullTerminatedLatin1("CaféÉ", buf, 0, 4, truncate: true);
        truncWritten.Should().Be(3);
        NativeByteString.ReadNullTerminatedLatin1(buf, 0, 4).Should().Be("Caf");

        Action outOfRange = () => NativeByteString.WriteNullTerminatedLatin1("żółć", buf, 0, buf.Length);
        outOfRange.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Utf8FixedBufferHelpers_RoundTripTruncateOnScalarBoundariesAndValidate()
    {
        var buf = new byte[16];
        const string sample = "A😀B"; // 1 + 4 + 1 = 6 UTF-8 bytes

        var written = NativeByteString.WriteNullTerminatedUtf8(sample, buf, 0, buf.Length);
        written.Should().Be(6);
        buf[6].Should().Be(0);
        NativeByteString.ReadNullTerminatedUtf8(buf, 0, buf.Length).Should().Be(sample);

        // TryWrite returns false when capacity < 7 (6 payload + NUL)
        NativeByteString.TryWriteNullTerminatedUtf8(sample, buf, 0, 6, out var failedBytes).Should().BeFalse();
        failedBytes.Should().Be(0);

        NativeByteString.TryWriteNullTerminatedUtf8(sample, buf, 0, 7, out var okBytes).Should().BeTrue();
        okBytes.Should().Be(6);

        // Truncating into 4-byte buffer (3 payload + NUL) must stop before 4-byte emoji -> "A"
        var trunc3 = new byte[4];
        NativeByteString.WriteNullTerminatedUtf8(sample, trunc3, 0, trunc3.Length, truncate: true).Should().Be(1);
        NativeByteString.ReadNullTerminatedUtf8(trunc3, 0, trunc3.Length).Should().Be("A");

        // Truncating into 6-byte buffer (5 payload + NUL) fits "A😀" (5 bytes) cleanly
        var trunc5 = new byte[6];
        NativeByteString.WriteNullTerminatedUtf8(sample, trunc5, 0, trunc5.Length, truncate: true).Should().Be(5);
        NativeByteString.ReadNullTerminatedUtf8(trunc5, 0, trunc5.Length).Should().Be("A😀");

        // Invalid UTF-8 throws DecoderFallbackException
        var badUtf8 = new byte[] { 0xFF, 0xFE, 0x00 };
        Action readBad = () => _ = NativeByteString.ReadNullTerminatedUtf8(badUtf8, 0, badUtf8.Length);
        readBad.Should().Throw<DecoderFallbackException>();
    }

    [Fact]
    public void Utf16FixedBufferHelpers_RoundTripTruncateWithoutSplittingSurrogatesAndValidate()
    {
        var buf = new char[8];
        const string sample = "A😀B"; // 1 + 2 + 1 = 4 UTF-16 chars

        var written = NativeByteString.WriteNullTerminatedUtf16(sample, buf, 0, buf.Length);
        written.Should().Be(4);
        buf[4].Should().Be('\0');
        NativeByteString.ReadNullTerminatedUtf16(buf, 0, buf.Length).Should().Be(sample);

        // Truncating into 3-char buffer (2 payload + NUL) must not leave unpaired high surrogate -> "A"
        var trunc2 = new char[3];
        NativeByteString.WriteNullTerminatedUtf16(sample, trunc2, 0, trunc2.Length, truncate: true).Should().Be(1);
        NativeByteString.ReadNullTerminatedUtf16(trunc2, 0, trunc2.Length).Should().Be("A");

        // Truncating into 4-char buffer (3 payload + NUL) fits "A😀"
        var trunc3 = new char[4];
        NativeByteString.WriteNullTerminatedUtf16(sample, trunc3, 0, trunc3.Length, truncate: true).Should().Be(3);
        NativeByteString.ReadNullTerminatedUtf16(trunc3, 0, trunc3.Length).Should().Be("A😀");

        Action embeddedNul = () => NativeByteString.WriteNullTerminatedUtf16("A\0B", buf, 0, buf.Length);
        embeddedNul.Should().Throw<ArgumentException>();
    }

#if NET10_0_OR_GREATER
    [Fact]
    public void SpanV6Overloads_RoundTripAndTruncateSafely()
    {
        Span<byte> asciiBuf = stackalloc byte[4];
        NativeByteString.WriteNullTerminatedAscii("HELLO".AsSpan(), asciiBuf, truncate: true).Should().Be(3);
        NativeByteString.ReadNullTerminatedAscii(asciiBuf).Should().Be("HEL");

        Span<byte> latinBuf = stackalloc byte[5];
        NativeByteString.WriteNullTerminatedLatin1("Café".AsSpan(), latinBuf).Should().Be(4);
        NativeByteString.ReadNullTerminatedLatin1(latinBuf).Should().Be("Café");

        Span<byte> utf8Buf = stackalloc byte[6];
        NativeByteString.WriteNullTerminatedUtf8("A😀B".AsSpan(), utf8Buf, truncate: true).Should().Be(5);
        NativeByteString.ReadNullTerminatedUtf8(utf8Buf).Should().Be("A😀");
        NativeByteString.TryWriteNullTerminatedUtf8("A😀B".AsSpan(), utf8Buf, out var failCount).Should().BeFalse();
        failCount.Should().Be(0);

        Span<char> utf16Buf = stackalloc char[3];
        NativeByteString.WriteNullTerminatedUtf16("A😀B".AsSpan(), utf16Buf, truncate: true).Should().Be(1);
        NativeByteString.ReadNullTerminatedUtf16(utf16Buf).Should().Be("A");
    }
#endif
}
