using System;
using System.Globalization;
#if NET10_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif
using System.Runtime.InteropServices;
using System.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Provides deterministic fixed-buffer byte-string marshaling helpers for C NUL-terminated ASCII, Latin-1, UTF-8,
/// and UTF-16 (<c>wchar_t</c>) buffers, space-padded Fortran <c>CHARACTER*N</c> buffers, and length-prefixed
/// Pascal/Borland Delphi <c>ShortString</c> buffers.
/// </summary>
public static partial class NativeByteString
{
    private const int MaxShortStringPayloadBytes = 255;
    private const int MaxShortStringBufferBytes = MaxShortStringPayloadBytes + 1;
    private const byte SpaceByte = 0x20;

    private static readonly UTF8Encoding _strictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <c>destination[offset .. offset + count)</c>.
    /// </summary>
    /// <param name="value">7-bit ASCII string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least <c>value.Length + 1</c>).</param>
    /// <returns>The number of non-NUL ASCII character bytes written (<c>value.Length</c>).</returns>
    public static int WriteNullTerminatedAscii(
        string value,
        byte[] destination,
        int offset,
        int count)
    {
        return WriteNullTerminatedAscii(value, destination, offset, count, truncate: false);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <c>destination[offset .. offset + count)</c>, optionally truncating to
    /// <c>count - 1</c> bytes when <paramref name="truncate"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="value">7-bit ASCII string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input to fit <c>count - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL ASCII character bytes written.</returns>
    public static int WriteNullTerminatedAscii(
        string value,
        byte[] destination,
        int offset,
        int count,
        bool truncate)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));
        ValidateAsciiCharactersNoEmbeddedNull(value);

        var maxPayload = count - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII string length ({value.Length}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        for (var i = 0; i < written; i++)
        {
            destination[offset + i] = (byte)value[i];
        }

        Array.Clear(destination, offset + written, count - written);
        return written;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <paramref name="destination"/>.
    /// </summary>
    /// <param name="value">7-bit ASCII character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least <c>value.Length + 1</c>).</param>
    /// <returns>The number of non-NUL ASCII character bytes written (<c>value.Length</c>).</returns>
    public static int WriteNullTerminatedAscii(
        ReadOnlySpan<char> value,
        Span<byte> destination)
    {
        return WriteNullTerminatedAscii(value, destination, truncate: false);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <paramref name="destination"/>, optionally truncating to
    /// <c>destination.Length - 1</c> bytes when <paramref name="truncate"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="value">7-bit ASCII character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input to fit <c>destination.Length - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL ASCII character bytes written.</returns>
    public static int WriteNullTerminatedAscii(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        bool truncate)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        ValidateAsciiCharactersNoEmbeddedNull(value);
        var maxPayload = destination.Length - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII span length ({value.Length}) exceeds null-terminated destination capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        for (var i = 0; i < written; i++)
        {
            destination[i] = (byte)value[i];
        }

        destination.Slice(written).Clear();
        return written;
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) 7-bit ASCII string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of bytes to inspect.</param>
    /// <returns>The decoded ASCII string.</returns>
    public static string ReadNullTerminatedAscii(
        byte[] source,
        int offset,
        int count)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count)
        {
            var b = source[offset + length];
            if (b == 0)
            {
                break;
            }

            if (b > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Non-ASCII byte 0x{b:X2} encountered at buffer index {length.ToString(CultureInfo.InvariantCulture)}.");
            }

            length++;
        }

        return length == 0 ? string.Empty : Encoding.ASCII.GetString(source, offset, length);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) 7-bit ASCII string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte span.</param>
    /// <returns>The decoded ASCII string.</returns>
    public static string ReadNullTerminatedAscii(ReadOnlySpan<byte> source)
    {
        var length = 0;
        while (length < source.Length)
        {
            var b = source[length];
            if (b == 0)
            {
                break;
            }

            if (b > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Non-ASCII byte 0x{b:X2} encountered at span index {length.ToString(CultureInfo.InvariantCulture)}.");
            }

            length++;
        }

        return length == 0 ? string.Empty : Encoding.ASCII.GetString(source.Slice(0, length));
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> as ISO-8859-1 (Latin-1) into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <c>destination[offset .. offset + count)</c>.
    /// </summary>
    /// <param name="value">ISO-8859-1 string (<c>U+0001..U+00FF</c>) without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input to fit <c>count - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL Latin-1 character bytes written.</returns>
    public static int WriteNullTerminatedLatin1(
        string value,
        byte[] destination,
        int offset,
        int count,
        bool truncate = false)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));
        ValidateLatin1CharactersNoEmbeddedNull(value);

        var maxPayload = count - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"Latin-1 string length ({value.Length}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        for (var i = 0; i < written; i++)
        {
            destination[offset + i] = (byte)value[i];
        }

        Array.Clear(destination, offset + written, count - written);
        return written;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> as ISO-8859-1 (Latin-1) into <paramref name="destination"/>, writes a trailing NUL terminator,
    /// and zeroes all remaining bytes in <paramref name="destination"/>.
    /// </summary>
    /// <param name="value">ISO-8859-1 character span (<c>U+0001..U+00FF</c>) without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input to fit <c>destination.Length - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL Latin-1 character bytes written.</returns>
    public static int WriteNullTerminatedLatin1(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        bool truncate = false)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        ValidateLatin1CharactersNoEmbeddedNull(value);
        var maxPayload = destination.Length - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"Latin-1 span length ({value.Length}) exceeds null-terminated destination capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        for (var i = 0; i < written; i++)
        {
            destination[i] = (byte)value[i];
        }

        destination.Slice(written).Clear();
        return written;
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) ISO-8859-1 (Latin-1) string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of bytes to inspect.</param>
    /// <returns>The decoded ISO-8859-1 string.</returns>
    public static string ReadNullTerminatedLatin1(
        byte[] source,
        int offset,
        int count)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count
               && source[offset + length] != 0)
        {
            length++;
        }

        if (length == 0)
        {
            return string.Empty;
        }

        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = (char)source[offset + i];
        }

        return new string(chars);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) ISO-8859-1 (Latin-1) string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte span.</param>
    /// <returns>The decoded ISO-8859-1 string.</returns>
    public static string ReadNullTerminatedLatin1(ReadOnlySpan<byte> source)
    {
        var nulIndex = source.IndexOf((byte)0);
        var slice = nulIndex >= 0 ? source.Slice(0, nulIndex) : source;
        return slice.IsEmpty ? string.Empty : Encoding.Latin1.GetString(slice);
    }
#endif

    /// <summary>
    /// Reads a NUL-terminated ISO-8859-1 (Latin-1) byte string from <paramref name="pointer"/> up to
    /// <paramref name="maxBytes"/> bytes, returning <see cref="string.Empty"/> when <paramref name="pointer"/> is zero.
    /// </summary>
    /// <param name="pointer">Native pointer to a NUL-terminated Latin-1 byte string, or zero.</param>
    /// <param name="maxBytes">Maximum number of bytes to inspect (must be positive).</param>
    /// <returns>The decoded managed string, or <see cref="string.Empty"/> when <paramref name="pointer"/> is zero.</returns>
    public static string ReadNullTerminatedLatin1(
        nint pointer,
        int maxBytes = int.MaxValue)
    {
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes), maxBytes, "Maximum byte count must be positive.");
        }

        if (pointer == 0)
        {
            return string.Empty;
        }

        var length = 0;
        while (length < maxBytes && Marshal.ReadByte(pointer, length) != 0)
        {
            length++;
        }

        if (length == 0)
        {
            return string.Empty;
        }

        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = (char)Marshal.ReadByte(pointer, i);
        }

        return new string(chars);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/>, writes a trailing NUL byte,
    /// and zeroes all remaining bytes in <c>destination[offset .. offset + count)</c>.
    /// When <paramref name="truncate"/> is <see langword="true"/>, truncation always stops on a valid Unicode scalar boundary.
    /// </summary>
    /// <param name="value">Valid Unicode string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates at a Unicode scalar boundary to fit <c>count - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL UTF-8 bytes written.</returns>
    public static int WriteNullTerminatedUtf8(
        string value,
        byte[] destination,
        int offset,
        int count,
        bool truncate = false)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));

        var maxPayload = count - 1;
        var fittingChars = MeasureUtf8AndFindTruncatedCharLength(value, maxPayload, out var totalByteCount);
        if (!truncate && totalByteCount > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                totalByteCount,
                $"UTF-8 encoded length ({totalByteCount.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
        }

        var charCount = totalByteCount <= maxPayload ? value.Length : fittingChars;
        var written = charCount == 0
            ? 0
            : _strictUtf8.GetBytes(value, 0, charCount, destination, offset);
        Array.Clear(destination, offset + written, count - written);
        return written;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/>, writes a trailing NUL byte,
    /// and zeroes all remaining bytes in <paramref name="destination"/>.
    /// When <paramref name="truncate"/> is <see langword="true"/>, truncation always stops on a valid Unicode scalar boundary.
    /// </summary>
    /// <param name="value">Valid Unicode character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates at a Unicode scalar boundary to fit <c>destination.Length - 1</c> bytes instead of throwing.</param>
    /// <returns>The number of non-NUL UTF-8 bytes written.</returns>
    public static int WriteNullTerminatedUtf8(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        bool truncate = false)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        var maxPayload = destination.Length - 1;
        var fittingChars = MeasureUtf8AndFindTruncatedCharLength(value, maxPayload, out var totalByteCount);
        if (!truncate && totalByteCount > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                totalByteCount,
                $"UTF-8 encoded length ({totalByteCount.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated destination capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
        }

        var charCount = totalByteCount <= maxPayload ? value.Length : fittingChars;
        var written = charCount == 0
            ? 0
            : _strictUtf8.GetBytes(value.Slice(0, charCount), destination.Slice(0, maxPayload));
        destination.Slice(written).Clear();
        return written;
    }
#endif

    /// <summary>
    /// Attempts to encode <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/> with a trailing NUL byte
    /// and zeroed trailing bytes. Returns <see langword="false"/> without modifying <paramref name="destination"/> when the encoded
    /// UTF-8 payload exceeds <c>count - 1</c> bytes.
    /// </summary>
    /// <param name="value">Valid Unicode string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="bytesWritten">Receives the number of non-NUL UTF-8 bytes written when successful; otherwise <c>0</c>.</param>
    /// <returns><see langword="true"/> if <paramref name="value"/> fit in <c>count - 1</c> bytes; otherwise <see langword="false"/>.</returns>
    public static bool TryWriteNullTerminatedUtf8(
        string value,
        byte[] destination,
        int offset,
        int count,
        out int bytesWritten)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));

        var maxPayload = count - 1;
        _ = MeasureUtf8AndFindTruncatedCharLength(value, maxPayload, out var totalByteCount);
        if (totalByteCount > maxPayload)
        {
            bytesWritten = 0;
            return false;
        }

        var written = value.Length == 0
            ? 0
            : _strictUtf8.GetBytes(value, 0, value.Length, destination, offset);
        Array.Clear(destination, offset + written, count - written);
        bytesWritten = written;
        return true;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Attempts to encode <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/> with a trailing NUL byte
    /// and zeroed trailing bytes. Returns <see langword="false"/> without modifying <paramref name="destination"/> when the encoded
    /// UTF-8 payload exceeds <c>destination.Length - 1</c> bytes.
    /// </summary>
    /// <param name="value">Valid Unicode character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="bytesWritten">Receives the number of non-NUL UTF-8 bytes written when successful; otherwise <c>0</c>.</param>
    /// <returns><see langword="true"/> if <paramref name="value"/> fit in <c>destination.Length - 1</c> bytes; otherwise <see langword="false"/>.</returns>
    public static bool TryWriteNullTerminatedUtf8(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        out int bytesWritten)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        var maxPayload = destination.Length - 1;
        _ = MeasureUtf8AndFindTruncatedCharLength(value, maxPayload, out var totalByteCount);
        if (totalByteCount > maxPayload)
        {
            bytesWritten = 0;
            return false;
        }

        var written = value.IsEmpty
            ? 0
            : _strictUtf8.GetBytes(value, destination.Slice(0, maxPayload));
        destination.Slice(written).Clear();
        bytesWritten = written;
        return true;
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) strict UTF-8 string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of bytes to inspect.</param>
    /// <returns>The decoded UTF-8 string.</returns>
    public static string ReadNullTerminatedUtf8(
        byte[] source,
        int offset,
        int count)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count
               && source[offset + length] != 0)
        {
            length++;
        }

        return length == 0 ? string.Empty : _strictUtf8.GetString(source, offset, length);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) strict UTF-8 string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte span.</param>
    /// <returns>The decoded UTF-8 string.</returns>
    public static string ReadNullTerminatedUtf8(ReadOnlySpan<byte> source)
    {
        var nulIndex = source.IndexOf((byte)0);
        var slice = nulIndex >= 0 ? source.Slice(0, nulIndex) : source;
        return slice.IsEmpty ? string.Empty : _strictUtf8.GetString(slice);
    }
#endif

    /// <summary>
    /// Copies <paramref name="value"/> into a fixed UTF-16 (<c>wchar_t</c>) buffer, writes a trailing NUL character,
    /// and zeroes all remaining characters in <c>destination[offset .. offset + count)</c>.
    /// When <paramref name="truncate"/> is <see langword="true"/>, truncation never leaves an unpaired trailing high surrogate.
    /// </summary>
    /// <param name="value">String without embedded NUL characters.</param>
    /// <param name="destination">Destination UTF-16 character array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer length in UTF-16 code units (must be at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input cleanly to fit <c>count - 1</c> code units instead of throwing.</param>
    /// <returns>The number of non-NUL UTF-16 code units written.</returns>
    public static int WriteNullTerminatedUtf16(
        string value,
        char[] destination,
        int offset,
        int count,
        bool truncate = false)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateCharBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));
        ValidateNoEmbeddedNull(value);

        var maxPayload = count - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"UTF-16 string length ({value.Length}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        if (written < value.Length
            && written > 0
            && char.IsHighSurrogate(value[written - 1]))
        {
            written--;
        }

        if (written > 0)
        {
            value.CopyTo(0, destination, offset, written);
        }

        Array.Clear(destination, offset + written, count - written);
        return written;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Copies <paramref name="value"/> into a fixed UTF-16 (<c>wchar_t</c>) span, writes a trailing NUL character,
    /// and zeroes all remaining characters in <paramref name="destination"/>.
    /// When <paramref name="truncate"/> is <see langword="true"/>, truncation never leaves an unpaired trailing high surrogate.
    /// </summary>
    /// <param name="value">Character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination UTF-16 span (must have length at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates overlong input cleanly to fit <c>destination.Length - 1</c> code units instead of throwing.</param>
    /// <returns>The number of non-NUL UTF-16 code units written.</returns>
    public static int WriteNullTerminatedUtf16(
        ReadOnlySpan<char> value,
        Span<char> destination,
        bool truncate = false)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        ValidateNoEmbeddedNull(value);
        var maxPayload = destination.Length - 1;
        if (!truncate && value.Length > maxPayload)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"UTF-16 span length ({value.Length}) exceeds null-terminated destination capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        var written = value.Length <= maxPayload ? value.Length : maxPayload;
        if (written < value.Length
            && written > 0
            && char.IsHighSurrogate(value[written - 1]))
        {
            written--;
        }

        if (written > 0)
        {
            value.Slice(0, written).CopyTo(destination);
        }

        destination.Slice(written).Clear();
        return written;
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL character is present) UTF-16 (<c>wchar_t</c>) string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source UTF-16 character array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of UTF-16 code units to inspect.</param>
    /// <returns>The decoded UTF-16 string.</returns>
    public static string ReadNullTerminatedUtf16(
        char[] source,
        int offset,
        int count)
    {
        ValidateCharBufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count
               && source[offset + length] != '\0')
        {
            length++;
        }

        return length == 0 ? string.Empty : new string(source, offset, length);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL character is present) UTF-16 (<c>wchar_t</c>) string from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source UTF-16 character span.</param>
    /// <returns>The decoded UTF-16 string.</returns>
    public static string ReadNullTerminatedUtf16(ReadOnlySpan<char> source)
    {
        var nulIndex = source.IndexOf('\0');
        var slice = nulIndex >= 0 ? source.Slice(0, nulIndex) : source;
        return slice.IsEmpty ? string.Empty : new string(slice);
    }

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL code unit is present) UTF-16 (<c>wchar_t</c>) string
    /// from a raw <see cref="ushort"/> code-unit buffer.
    /// </summary>
    /// <param name="source">Source UTF-16 code-unit span.</param>
    /// <returns>The decoded UTF-16 string.</returns>
    public static string ReadNullTerminatedUtf16(ReadOnlySpan<ushort> source)
    {
        return ReadNullTerminatedUtf16(MemoryMarshal.Cast<ushort, char>(source));
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL code unit is present) UTF-16 (<c>wchar_t</c>) string
    /// from a raw <see cref="ushort"/> code-unit array slice.
    /// </summary>
    /// <param name="source">Source UTF-16 code-unit array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of UTF-16 code units to inspect.</param>
    /// <returns>The decoded UTF-16 string.</returns>
    public static string ReadNullTerminatedUtf16(
        ushort[] source,
        int offset,
        int count)
    {
        ValidateUInt16BufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count
               && source[offset + length] != 0)
        {
            length++;
        }

        if (length == 0)
        {
            return string.Empty;
        }

        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = (char)source[offset + i];
        }

        return new string(chars);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into a fixed-width Fortran <c>CHARACTER*N</c> buffer,
    /// padding any remaining trailing bytes with ASCII spaces (<c>0x20</c>) without writing a NUL byte.
    /// </summary>
    /// <param name="value">7-bit ASCII string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed character buffer width (<c>N</c>).</param>
    public static void WriteSpacePaddedAscii(
        string value,
        byte[] destination,
        int offset,
        int count)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateAsciiCharactersNoEmbeddedNull(value);
        if (value.Length > count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII string length ({value.Length}) exceeds fixed CHARACTER*{count.ToString(CultureInfo.InvariantCulture)} buffer width.");
        }

        for (var i = 0; i < value.Length; i++)
        {
            destination[offset + i] = (byte)value[i];
        }

        for (var i = value.Length; i < count; i++)
        {
            destination[offset + i] = SpaceByte;
        }
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> as 7-bit ASCII into a fixed-width Fortran <c>CHARACTER*N</c> span,
    /// padding trailing bytes with ASCII spaces (<c>0x20</c>) without writing a NUL terminator.
    /// </summary>
    /// <param name="value">7-bit ASCII character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed-width destination byte span.</param>
    public static void WriteSpacePaddedAscii(
        ReadOnlySpan<char> value,
        Span<byte> destination)
    {
        ValidateAsciiCharactersNoEmbeddedNull(value);
        if (value.Length > destination.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII span length ({value.Length}) exceeds fixed CHARACTER*{destination.Length} span width.");
        }

        for (var i = 0; i < value.Length; i++)
        {
            destination[i] = (byte)value[i];
        }

        destination.Slice(value.Length).Fill(SpaceByte);
    }
#endif

    /// <summary>
    /// Decodes a fixed-width Fortran <c>CHARACTER*N</c> 7-bit ASCII buffer, trimming trailing ASCII spaces (<c>0x20</c>)
    /// (and stopping at any earlier NUL byte).
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Fixed character buffer width (<c>N</c>).</param>
    /// <returns>The trimmed ASCII string.</returns>
    public static string ReadSpacePaddedAscii(
        byte[] source,
        int offset,
        int count)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
        var effectiveEnd = 0;
        while (effectiveEnd < count)
        {
            var b = source[offset + effectiveEnd];
            if (b == 0)
            {
                break;
            }

            if (b > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Non-ASCII byte 0x{b:X2} encountered at Fortran buffer index {effectiveEnd.ToString(CultureInfo.InvariantCulture)}.");
            }

            effectiveEnd++;
        }

        while (effectiveEnd > 0
               && source[offset + effectiveEnd - 1] == SpaceByte)
        {
            effectiveEnd--;
        }

        return effectiveEnd == 0 ? string.Empty : Encoding.ASCII.GetString(source, offset, effectiveEnd);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a fixed-width Fortran <c>CHARACTER*N</c> 7-bit ASCII span, trimming trailing ASCII spaces (<c>0x20</c>).
    /// </summary>
    /// <param name="source">Source byte span.</param>
    /// <returns>The trimmed ASCII string.</returns>
    public static string ReadSpacePaddedAscii(ReadOnlySpan<byte> source)
    {
        var effectiveEnd = 0;
        while (effectiveEnd < source.Length)
        {
            var b = source[effectiveEnd];
            if (b == 0)
            {
                break;
            }

            if (b > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Non-ASCII byte 0x{b:X2} encountered at Fortran span index {effectiveEnd.ToString(CultureInfo.InvariantCulture)}.");
            }

            effectiveEnd++;
        }

        while (effectiveEnd > 0
               && source[effectiveEnd - 1] == SpaceByte)
        {
            effectiveEnd--;
        }

        return effectiveEnd == 0 ? string.Empty : Encoding.ASCII.GetString(source.Slice(0, effectiveEnd));
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> as a length-prefixed Pascal / Borland Delphi <c>ShortString</c>
    /// (<c>destination[offset] = length</c>, followed by ASCII payload and zeroed trailing bytes).
    /// </summary>
    /// <param name="value">7-bit ASCII string without embedded NUL characters (<c>0..255</c> bytes).</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="capacity">Total <c>ShortString</c> slot byte length including the leading length byte (<c>1..256</c>).</param>
    public static void WriteShortStringAscii(
        string value,
        byte[] destination,
        int offset,
        int capacity)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, capacity, nameof(destination), nameof(capacity));
        if (capacity is < 1 or > MaxShortStringBufferBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                $"ShortString buffer capacity must be between 1 and {MaxShortStringBufferBytes} bytes (including length byte).");
        }

        ValidateAsciiCharactersNoEmbeddedNull(value);
        var maxChars = Math.Min(MaxShortStringPayloadBytes, capacity - 1);
        if (value.Length > maxChars)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII string length ({value.Length}) exceeds ShortString payload capacity ({maxChars.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        destination[offset] = (byte)value.Length;
        for (var i = 0; i < value.Length; i++)
        {
            destination[offset + 1 + i] = (byte)value[i];
        }

        var trailingStart = offset + 1 + value.Length;
        var trailingCount = capacity - 1 - value.Length;
        if (trailingCount > 0)
        {
            Array.Clear(destination, trailingStart, trailingCount);
        }
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> as a length-prefixed Pascal / Borland Delphi <c>ShortString</c> into <paramref name="destination"/>,
    /// zeroing unused trailing bytes.
    /// </summary>
    /// <param name="value">7-bit ASCII character span without embedded NUL characters (<c>0..255</c> chars).</param>
    /// <param name="destination">Total <c>ShortString</c> slot byte span (<c>1..256</c> bytes including leading length byte).</param>
    public static void WriteShortStringAscii(
        ReadOnlySpan<char> value,
        Span<byte> destination)
    {
        if (destination.IsEmpty
            || destination.Length > MaxShortStringBufferBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                destination.Length,
                $"ShortString destination span length must be between 1 and {MaxShortStringBufferBytes} bytes.");
        }

        ValidateAsciiCharactersNoEmbeddedNull(value);
        var maxChars = Math.Min(MaxShortStringPayloadBytes, destination.Length - 1);
        if (value.Length > maxChars)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value.Length,
                $"ASCII span length ({value.Length}) exceeds ShortString payload capacity ({maxChars.ToString(CultureInfo.InvariantCulture)} characters).");
        }

        destination[0] = (byte)value.Length;
        for (var i = 0; i < value.Length; i++)
        {
            destination[1 + i] = (byte)value[i];
        }

        destination.Slice(1 + value.Length).Clear();
    }
#endif

    /// <summary>
    /// Decodes a length-prefixed Pascal / Borland Delphi <c>ShortString</c> from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset of the leading length byte in <paramref name="source"/>.</param>
    /// <param name="maxLength">Available byte slice length starting at <paramref name="offset"/> (must be at least <c>1 + source[offset]</c>).</param>
    /// <returns>The decoded 7-bit ASCII string.</returns>
    public static string ReadShortStringAscii(
        byte[] source,
        int offset,
        int maxLength)
    {
        ValidateBufferSlice(source, offset, maxLength, nameof(source), nameof(maxLength));
        if (maxLength < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxLength),
                maxLength,
                "ShortString slice length must be at least 1 byte.");
        }

        var payloadLength = source[offset];
        if (payloadLength > maxLength - 1)
        {
            throw new ArgumentException(
                $"ShortString length prefix ({payloadLength}) exceeds available buffer payload capacity ({(maxLength - 1).ToString(CultureInfo.InvariantCulture)} bytes).",
                nameof(source));
        }

        for (var i = 1; i <= payloadLength; i++)
        {
            var b = source[offset + i];
            if (b is 0 or > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Invalid ShortString ASCII byte 0x{b:X2} at payload index {(i - 1).ToString(CultureInfo.InvariantCulture)}.");
            }
        }

        return payloadLength == 0 ? string.Empty : Encoding.ASCII.GetString(source, offset + 1, payloadLength);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a length-prefixed Pascal / Borland Delphi <c>ShortString</c> from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte span starting at the leading length byte.</param>
    /// <returns>The decoded 7-bit ASCII string.</returns>
    public static string ReadShortStringAscii(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(nameof(source), 0, "ShortString source span cannot be empty.");
        }

        var payloadLength = source[0];
        if (payloadLength > source.Length - 1)
        {
            throw new ArgumentException(
                $"ShortString length prefix ({payloadLength}) exceeds available span payload capacity ({(source.Length - 1).ToString(CultureInfo.InvariantCulture)} bytes).",
                nameof(source));
        }

        for (var i = 1; i <= payloadLength; i++)
        {
            var b = source[i];
            if (b is 0 or > 0x7F)
            {
                throw new DecoderFallbackException(
                    $"Invalid ShortString ASCII byte 0x{b:X2} at payload index {(i - 1).ToString(CultureInfo.InvariantCulture)}.");
            }
        }

        return payloadLength == 0 ? string.Empty : Encoding.ASCII.GetString(source.Slice(1, payloadLength));
    }
#endif

    /// <summary>
    /// Reads a NUL-terminated system ANSI string from <paramref name="pointer"/>, returning <see cref="string.Empty"/>
    /// when <paramref name="pointer"/> is zero.
    /// </summary>
    /// <param name="pointer">Native pointer to a NUL-terminated ANSI byte string, or zero.</param>
    /// <returns>The decoded managed string, or <see cref="string.Empty"/> when <paramref name="pointer"/> is zero.</returns>
    public static string ReadNullTerminatedAnsi(nint pointer) =>
        pointer == 0
            ? string.Empty
            : Marshal.PtrToStringAnsi(pointer) ?? string.Empty;

    /// <summary>
    /// Allocates an owned <see cref="UnmanagedScratchBuffer"/> containing the NUL-terminated system ANSI encoding
    /// (<c>CP_ACP</c> on Windows) of <paramref name="value"/>.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> holding the NUL-terminated ANSI bytes.</returns>
    public static UnmanagedScratchBuffer AllocateNullTerminatedAnsi(string value)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateNoEmbeddedNull(value);

        var hglobal = Marshal.StringToHGlobalAnsi(value);
        try
        {
            var payloadLength = 0;
            while (Marshal.ReadByte(hglobal, payloadLength) != 0)
            {
                payloadLength++;
            }

            var totalBytes = NativeMemoryValidation.CheckedNullTerminatedByteCount(payloadLength);
            var scratch = new UnmanagedScratchBuffer(totalBytes, zeroMemory: false);
            try
            {
                using var lease = scratch.AcquirePointerLease();
                CopyNativeBytes(hglobal, lease.Pointer, totalBytes);
                return scratch;
            }
            catch
            {
                scratch.Dispose();
                throw;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(hglobal);
        }
    }

    /// <summary>
    /// Allocates an owned <see cref="UnmanagedScratchBuffer"/> containing the NUL-terminated ISO-8859-1 (Latin-1)
    /// encoding of <paramref name="value"/>.
    /// </summary>
    /// <param name="value">ISO-8859-1 string without embedded NUL characters.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> holding the NUL-terminated Latin-1 bytes.</returns>
    public static UnmanagedScratchBuffer AllocateNullTerminatedLatin1(string value)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateLatin1CharactersNoEmbeddedNull(value);

        var totalBytes = NativeMemoryValidation.CheckedNullTerminatedByteCount(value.Length);
        var scratch = new UnmanagedScratchBuffer(totalBytes, zeroMemory: false);
        try
        {
            using var lease = scratch.AcquirePointerLease();
            for (var i = 0; i < value.Length; i++)
            {
                Marshal.WriteByte(lease.Pointer, i, (byte)value[i]);
            }

            Marshal.WriteByte(lease.Pointer, value.Length, 0);
            return scratch;
        }
        catch
        {
            scratch.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Encodes <paramref name="value"/> using <paramref name="encoding"/> into <paramref name="destination"/>,
    /// writes a trailing NUL terminator, and zeroes all remaining bytes in <c>destination[offset .. offset + count)</c>.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="encoding">Single-byte or multi-byte encoding (for example <see cref="Encoding.ASCII"/> or Windows-1252).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates safely on character boundaries to fit <c>count - 1</c> bytes.</param>
    /// <returns>The number of non-NUL payload bytes written.</returns>
    public static int WriteNullTerminated(
        string value,
        byte[] destination,
        int offset,
        int count,
        Encoding encoding,
        bool truncate = false)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(encoding);
#else
        if (encoding is null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }
#endif

        ValidateNoEmbeddedNull(value);

        var maxPayload = count - 1;
        if (!truncate)
        {
            var required = encoding.GetByteCount(value);
            if (required > maxPayload)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    required,
                    $"Encoded byte length ({required.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
            }

            var written = required == 0 ? 0 : encoding.GetBytes(value, 0, value.Length, destination, offset);
            Array.Clear(destination, offset + written, count - written);
            return written;
        }

        var truncatedWritten = 0;
        if (value.Length > 0 && maxPayload > 0)
        {
            var chars = value.ToCharArray();
            var encoder = encoding.GetEncoder();
            encoder.Convert(
                chars,
                0,
                chars.Length,
                destination,
                offset,
                maxPayload,
                flush: true,
                out _,
                out truncatedWritten,
                out _);
        }

        Array.Clear(destination, offset + truncatedWritten, count - truncatedWritten);
        return truncatedWritten;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> using <paramref name="encoding"/> into <paramref name="destination"/>,
    /// writes a trailing NUL terminator, and zeroes all remaining bytes in <paramref name="destination"/>.
    /// </summary>
    /// <param name="value">Input character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="encoding">Single-byte or multi-byte encoding.</param>
    /// <param name="truncate">When <see langword="true"/>, truncates safely on character boundaries to fit <c>destination.Length - 1</c> bytes.</param>
    /// <returns>The number of non-NUL payload bytes written.</returns>
    public static int WriteNullTerminated(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        Encoding encoding,
        bool truncate = false)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        ValidateNoEmbeddedNull(value);

        var maxPayload = destination.Length - 1;
        if (!truncate)
        {
            var required = encoding.GetByteCount(value);
            if (required > maxPayload)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    required,
                    $"Encoded byte length ({required.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
            }

            var written = required == 0 ? 0 : encoding.GetBytes(value, destination.Slice(0, maxPayload));
            destination.Slice(written).Clear();
            return written;
        }

        var truncatedWritten = 0;
        if (!value.IsEmpty && maxPayload > 0)
        {
            var encoder = encoding.GetEncoder();
            encoder.Convert(
                value,
                destination.Slice(0, maxPayload),
                flush: true,
                out _,
                out truncatedWritten,
                out _);
        }

        destination.Slice(truncatedWritten).Clear();
        return truncatedWritten;
    }
#endif

    /// <summary>
    /// Reads a NUL-terminated byte string from <c>source[offset .. offset + count)</c> using <paramref name="encoding"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Fixed buffer byte length.</param>
    /// <param name="encoding">Encoding used to decode bytes before the first NUL byte.</param>
    /// <returns>The decoded managed string.</returns>
    public static string ReadNullTerminated(
        byte[] source,
        int offset,
        int count,
        Encoding encoding)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(encoding);
#else
        if (encoding is null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }
#endif

        var length = 0;
        while (length < count && source[offset + length] != 0)
        {
            length++;
        }

        return length == 0 ? string.Empty : encoding.GetString(source, offset, length);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Reads a NUL-terminated byte string from <paramref name="source"/> using <paramref name="encoding"/>.
    /// </summary>
    /// <param name="source">Fixed source byte span.</param>
    /// <param name="encoding">Encoding used to decode bytes before the first NUL byte.</param>
    /// <returns>The decoded managed string.</returns>
    public static string ReadNullTerminated(
        ReadOnlySpan<byte> source,
        Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        var nullIndex = source.IndexOf((byte)0);
        var slice = nullIndex >= 0 ? source.Slice(0, nullIndex) : source;
        return slice.IsEmpty ? string.Empty : encoding.GetString(slice);
    }
#endif

    /// <summary>
    /// Validates that <paramref name="value"/> does not contain embedded NUL (<c>'\0'</c>) characters.
    /// Returns without throwing when <paramref name="value"/> is <see langword="null"/>.
    /// </summary>
    /// <param name="value">Optional string to validate.</param>
    /// <param name="paramName">Optional parameter name reported in <see cref="ArgumentException.ParamName"/>.</param>
    public static void ValidateNoEmbeddedNull(
        string? value,
#if NET10_0_OR_GREATER
        [CallerArgumentExpression(nameof(value))]
#endif
        string? paramName = null)
    {
        if (value is null)
        {
            return;
        }

#pragma warning disable CC0006 // Keep indexed loop for zero-overhead scanning.
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\0')
            {
                throw new ArgumentException(
                    "String value cannot contain embedded NUL characters.",
                    paramName ?? nameof(value));
            }
        }
#pragma warning restore CC0006
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Validates that <paramref name="value"/> does not contain embedded NUL (<c>'\0'</c>) characters.
    /// </summary>
    /// <param name="value">Character span to validate.</param>
    /// <param name="paramName">Optional parameter name reported in <see cref="ArgumentException.ParamName"/>.</param>
    public static void ValidateNoEmbeddedNull(
        ReadOnlySpan<char> value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value.IndexOf('\0') >= 0)
        {
            throw new ArgumentException(
                "String value cannot contain embedded NUL characters.",
                paramName ?? nameof(value));
        }
    }
#endif

#pragma warning disable S6640 // Bounded native memory copy between verified non-overlapping allocations.
    private static unsafe void CopyNativeBytes(
        nint source,
        nint destination,
        int byteCount)
    {
        Buffer.MemoryCopy((void*)source, (void*)destination, byteCount, byteCount);
    }
#pragma warning restore S6640

    private static void ValidateStringNotNull(
        string value,
        string paramName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    private static void ValidateMinNullTerminatedCount(
        int count,
        string paramName)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                count,
                "Null-terminated buffer length must be at least 1 element.");
        }
    }

    private static void ValidateBufferSlice(
        byte[] buffer,
        int offset,
        int length,
        string bufferParam,
        string lengthParam)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(bufferParam);
        }

        if (offset < 0
            || offset > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Buffer offset is out of range.");
        }

        if (length < 0
            || offset > buffer.Length - length)
        {
            throw new ArgumentOutOfRangeException(lengthParam, length, "Buffer slice length exceeds array bounds.");
        }
    }

    private static void ValidateCharBufferSlice(
        char[] buffer,
        int offset,
        int length,
        string bufferParam,
        string lengthParam)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(bufferParam);
        }

        if (offset < 0
            || offset > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Buffer offset is out of range.");
        }

        if (length < 0
            || offset > buffer.Length - length)
        {
            throw new ArgumentOutOfRangeException(lengthParam, length, "Buffer slice length exceeds array bounds.");
        }
    }

    private static void ValidateAsciiCharactersNoEmbeddedNull(string value)
    {
#pragma warning disable CC0006 // Keep indexed loop for zero-overhead scanning.
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\0')
            {
                throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
            }

            if (ch > 0x7F)
            {
                throw new ArgumentException("String value must contain only 7-bit ASCII characters.", nameof(value));
            }
        }
#pragma warning restore CC0006
    }

#if NET10_0_OR_GREATER
    private static void ValidateAsciiCharactersNoEmbeddedNull(ReadOnlySpan<char> value)
    {
#pragma warning disable CC0006 // Keep indexed loop for zero-overhead scanning.
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\0')
            {
                throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
            }

            if (ch > 0x7F)
            {
                throw new ArgumentException("String value must contain only 7-bit ASCII characters.", nameof(value));
            }
        }
#pragma warning restore CC0006
    }
#endif

    private static void ValidateLatin1CharactersNoEmbeddedNull(string value)
    {
#pragma warning disable CC0006 // Keep indexed loop for zero-overhead scanning.
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\0')
            {
                throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
            }

            if (ch > 0xFF)
            {
                throw new ArgumentException(
                    "String value must contain only ISO-8859-1 (Latin-1) characters.",
                    nameof(value));
            }
        }
#pragma warning restore CC0006
    }

#if NET10_0_OR_GREATER
    private static void ValidateLatin1CharactersNoEmbeddedNull(ReadOnlySpan<char> value)
    {
#pragma warning disable CC0006 // Keep indexed loop for zero-overhead scanning.
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\0')
            {
                throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
            }

            if (ch > 0xFF)
            {
                throw new ArgumentException(
                    "String value must contain only ISO-8859-1 (Latin-1) characters.",
                    nameof(value));
            }
        }
#pragma warning restore CC0006
    }
#endif

    private static void ValidateUInt16BufferSlice(
        ushort[] buffer,
        int offset,
        int length,
        string bufferParam,
        string lengthParam)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(bufferParam);
        }

        if (offset < 0
            || offset > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Buffer offset is out of range.");
        }

        if (length < 0
            || offset > buffer.Length - length)
        {
            throw new ArgumentOutOfRangeException(lengthParam, length, "Buffer slice length exceeds array bounds.");
        }
    }

    private static int MeasureUtf8AndFindTruncatedCharLength(
        string value,
        int maxPayloadBytes,
        out int totalByteCount)
    {
        totalByteCount = 0;
        var fittingChars = 0;
        var stillFitting = true;
        for (var i = 0; i < value.Length; i++)
        {
            var utf8Bytes = MeasureNextScalarUtf8Bytes(value, ref i, out var charUnits);
            totalByteCount = checked(totalByteCount + utf8Bytes);
            if (stillFitting)
            {
                if (totalByteCount <= maxPayloadBytes)
                {
                    fittingChars += charUnits;
                }
                else
                {
                    stillFitting = false;
                }
            }
        }

        return fittingChars;
    }

#if NET10_0_OR_GREATER
    private static int MeasureUtf8AndFindTruncatedCharLength(
        ReadOnlySpan<char> value,
        int maxPayloadBytes,
        out int totalByteCount)
    {
        totalByteCount = 0;
        var fittingChars = 0;
        var stillFitting = true;
        for (var i = 0; i < value.Length; i++)
        {
            var utf8Bytes = MeasureNextScalarUtf8Bytes(value, ref i, out var charUnits);
            totalByteCount = checked(totalByteCount + utf8Bytes);
            if (stillFitting)
            {
                if (totalByteCount <= maxPayloadBytes)
                {
                    fittingChars += charUnits;
                }
                else
                {
                    stillFitting = false;
                }
            }
        }

        return fittingChars;
    }
#endif

    private static int MeasureNextScalarUtf8Bytes(
        string value,
        ref int index,
        out int charUnits)
    {
        var ch = value[index];
        if (ch == '\0')
        {
            throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
        }

        if (ch <= 0x7F)
        {
            charUnits = 1;
            return 1;
        }

        if (ch <= 0x7FF)
        {
            charUnits = 1;
            return 2;
        }

        if (char.IsHighSurrogate(ch))
        {
            if (index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]))
            {
                throw new EncoderFallbackException("String value contains an unpaired high surrogate.");
            }

            index++;
            charUnits = 2;
            return 4;
        }

        if (char.IsLowSurrogate(ch))
        {
            throw new EncoderFallbackException("String value contains an unpaired low surrogate.");
        }

        charUnits = 1;
        return 3;
    }

#if NET10_0_OR_GREATER
    private static int MeasureNextScalarUtf8Bytes(
        ReadOnlySpan<char> value,
        ref int index,
        out int charUnits)
    {
        var ch = value[index];
        if (ch == '\0')
        {
            throw new ArgumentException("String value cannot contain embedded NUL characters.", nameof(value));
        }

        if (ch <= 0x7F)
        {
            charUnits = 1;
            return 1;
        }

        if (ch <= 0x7FF)
        {
            charUnits = 1;
            return 2;
        }

        if (char.IsHighSurrogate(ch))
        {
            if (index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]))
            {
                throw new EncoderFallbackException("String value contains an unpaired high surrogate.");
            }

            index++;
            charUnits = 2;
            return 4;
        }

        if (char.IsLowSurrogate(ch))
        {
            throw new EncoderFallbackException("String value contains an unpaired low surrogate.");
        }

        charUnits = 1;
        return 3;
    }
#endif
}
