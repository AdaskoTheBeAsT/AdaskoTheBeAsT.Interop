using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable S6640 // NativeUtf8View directly dereferences caller-validated native UTF-8 byte pointers.

/// <summary>
/// Non-owning, stack-bound view over a borrowed native UTF-8 byte sequence.
/// </summary>
/// <remarks>
/// The caller owns and must keep the underlying native memory alive for the entire synchronous scope
/// in which this view is accessed. Equality (<see cref="Equals(NativeUtf8View)"/>, <c>==</c>, <c>!=</c>)
/// distinguishes a null native pointer (<see cref="IsNull"/>) from a non-null zero-length buffer,
/// whereas <see cref="SequenceEqual(byte[])"/> and span comparisons compare byte content only.
/// </remarks>
#pragma warning disable MA0077 // ref struct cannot implement IEquatable<NativeUtf8View> on all supported target frameworks.
[StructLayout(LayoutKind.Auto)]
public readonly ref struct NativeUtf8View
#pragma warning restore MA0077
{
    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private NativeUtf8View(
        nint pointer,
        int length)
    {
        Pointer = pointer;
        Length = length;
    }

    /// <summary>
    /// Gets a null <see cref="NativeUtf8View"/> (<see cref="IsNull"/> is <see langword="true"/>).
    /// </summary>
    public static NativeUtf8View Null => default;

    /// <summary>
    /// Gets the borrowed native byte pointer, or <c>0</c> when <see cref="IsNull"/> is <see langword="true"/>.
    /// </summary>
    public nint Pointer { get; }

    /// <summary>
    /// Gets the explicit byte length of the borrowed UTF-8 sequence.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets a value indicating whether the underlying native pointer is null (<c>0</c>).
    /// </summary>
    public bool IsNull => Pointer == 0;

    /// <summary>
    /// Gets a value indicating whether the viewed byte sequence has zero length.
    /// </summary>
    public bool IsEmpty => Length == 0;

#if NET10_0_OR_GREATER
    /// <summary>
    /// Gets a borrowed <see cref="ReadOnlySpan{T}"/> over the native UTF-8 bytes without allocating.
    /// </summary>
    public unsafe ReadOnlySpan<byte> Bytes => Length == 0
        ? ReadOnlySpan<byte>.Empty
        : new ReadOnlySpan<byte>((void*)Pointer, Length);
#endif

    /// <summary>
    /// Compares two views for equality, distinguishing a null view (<see cref="IsNull"/>) from a non-null empty view.
    /// </summary>
    /// <param name="left">Left view.</param>
    /// <param name="right">Right view.</param>
    /// <returns><see langword="true"/> if both views have matching nullness and identical UTF-8 byte sequences.</returns>
    public static bool operator ==(
        NativeUtf8View left,
        NativeUtf8View right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares two views for inequality, distinguishing a null view (<see cref="IsNull"/>) from a non-null empty view.
    /// </summary>
    /// <param name="left">Left view.</param>
    /// <param name="right">Right view.</param>
    /// <returns><see langword="true"/> if the views differ in nullness or UTF-8 byte content.</returns>
    public static bool operator !=(
        NativeUtf8View left,
        NativeUtf8View right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Creates a borrowed view from a native pointer and explicit unsigned byte length.
    /// </summary>
    /// <param name="pointer">Borrowed native pointer. Must be non-zero when <paramref name="byteLength"/> is positive.</param>
    /// <param name="byteLength">Explicit unsigned byte length.</param>
    /// <returns>A validated <see cref="NativeUtf8View"/>.</returns>
    public static NativeUtf8View FromPointer(
        nint pointer,
        nuint byteLength)
    {
        var checkedLength = NativeMemoryValidation.ValidatePointerAndLength(pointer, byteLength);
        return new NativeUtf8View(pointer, checkedLength);
    }

    /// <summary>
    /// Creates a borrowed view from a native pointer and explicit signed byte length.
    /// </summary>
    /// <param name="pointer">Borrowed native pointer. Must be non-zero when <paramref name="byteLength"/> is positive.</param>
    /// <param name="byteLength">Explicit non-negative byte length.</param>
    /// <returns>A validated <see cref="NativeUtf8View"/>.</returns>
    public static NativeUtf8View FromPointer(
        nint pointer,
        int byteLength)
    {
        NativeMemoryValidation.ValidatePointerAndLength(pointer, byteLength);
        return new NativeUtf8View(pointer, byteLength);
    }

    /// <summary>
    /// Creates a borrowed view from an unmanaged byte pointer and explicit unsigned byte length.
    /// </summary>
    /// <param name="pointer">Borrowed native byte pointer.</param>
    /// <param name="byteLength">Explicit unsigned byte length.</param>
    /// <returns>A validated <see cref="NativeUtf8View"/>.</returns>
    public static unsafe NativeUtf8View FromPointer(
        byte* pointer,
        nuint byteLength)
    {
        return FromPointer((nint)pointer, byteLength);
    }

    /// <summary>
    /// Creates a borrowed view from an unmanaged byte pointer and explicit signed byte length.
    /// </summary>
    /// <param name="pointer">Borrowed native byte pointer.</param>
    /// <param name="byteLength">Explicit non-negative byte length.</param>
    /// <returns>A validated <see cref="NativeUtf8View"/>.</returns>
    public static unsafe NativeUtf8View FromPointer(
        byte* pointer,
        int byteLength)
    {
        return FromPointer((nint)pointer, byteLength);
    }

    /// <summary>
    /// Creates a borrowed view over a NUL-terminated native UTF-8 buffer, scanning at most
    /// <paramref name="maxScanBytes"/> payload bytes before requiring a NUL terminator.
    /// </summary>
    /// <param name="pointer">Borrowed native NUL-terminated pointer, or <c>0</c> for <see cref="Null"/>.</param>
    /// <param name="maxScanBytes">Maximum number of non-NUL bytes permitted before the terminator.</param>
    /// <returns>A <see cref="NativeUtf8View"/> excluding the trailing NUL byte, or <see cref="Null"/> when <paramref name="pointer"/> is <c>0</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxScanBytes"/> is negative.</exception>
    /// <exception cref="InvalidDataException">No NUL byte was found within <paramref name="maxScanBytes"/> bytes.</exception>
    public static unsafe NativeUtf8View FromNullTerminated(
        nint pointer,
        int maxScanBytes)
    {
        if (maxScanBytes < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxScanBytes),
                maxScanBytes,
                "Maximum scan length must be non-negative.");
        }

        if (pointer == 0)
        {
            return Null;
        }

        var raw = (byte*)pointer;
#if NET10_0_OR_GREATER
        if (maxScanBytes == int.MaxValue)
        {
            var idx = new ReadOnlySpan<byte>(raw, int.MaxValue).IndexOf((byte)0);
            if (idx >= 0)
            {
                return new NativeUtf8View(pointer, idx);
            }

            if (raw[int.MaxValue] == 0)
            {
                return new NativeUtf8View(pointer, int.MaxValue);
            }
        }
        else
        {
            var idx = new ReadOnlySpan<byte>(raw, maxScanBytes + 1).IndexOf((byte)0);
            if (idx >= 0)
            {
                return new NativeUtf8View(pointer, idx);
            }
        }
#else
        for (var i = 0; i <= maxScanBytes; i++)
        {
            if (raw[i] == 0)
            {
                return new NativeUtf8View(pointer, i);
            }
        }
#endif

        throw new InvalidDataException(
            string.Format(
                CultureInfo.InvariantCulture,
                "Native UTF-8 buffer was not NUL-terminated within the permitted scan limit of {0} bytes.",
                maxScanBytes));
    }

    /// <summary>
    /// Creates a borrowed view over a NUL-terminated native UTF-8 buffer guaranteed by a trusted native ABI contract.
    /// </summary>
    /// <param name="pointer">Trusted NUL-terminated native pointer, or <c>0</c> for <see cref="Null"/>.</param>
    /// <returns>A <see cref="NativeUtf8View"/> excluding the trailing NUL byte, or <see cref="Null"/> when <paramref name="pointer"/> is <c>0</c>.</returns>
    /// <exception cref="OverflowException">No NUL byte was found within <see cref="int.MaxValue"/> bytes.</exception>
    public static unsafe NativeUtf8View FromTrustedNullTerminated(nint pointer)
    {
        if (pointer == 0)
        {
            return Null;
        }

        var raw = (byte*)pointer;
#if NET10_0_OR_GREATER
        var span = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(raw);
        return new NativeUtf8View(pointer, span.Length);
#else
        var length = 0;
        while (raw[length] != 0)
        {
            if (length == int.MaxValue)
            {
                throw new OverflowException(
                    "Trusted native UTF-8 string exceeds maximum supported 32-bit signed length.");
            }

            length++;
        }

        return new NativeUtf8View(pointer, length);
#endif
    }

    /// <summary>
    /// Determines whether this view equals <paramref name="other"/> without allocating managed memory,
    /// distinguishing null (<see cref="IsNull"/>) from non-null empty views.
    /// </summary>
    /// <param name="other">Other view to compare against.</param>
    /// <returns><see langword="true"/> when both views are null, or both are non-null with identical bytes.</returns>
    public unsafe bool Equals(NativeUtf8View other)
    {
        if (IsNull != other.IsNull)
        {
            return false;
        }

        if (IsNull)
        {
            return true;
        }

        if (Length != other.Length)
        {
            return false;
        }

        if (Length == 0 || Pointer == other.Pointer)
        {
            return true;
        }

#if NET10_0_OR_GREATER
        return Bytes.SequenceEqual(other.Bytes);
#else
        var left = (byte*)Pointer;
        var right = (byte*)other.Pointer;
        for (var i = 0; i < Length; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
#endif
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return false;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Compares the viewed byte content against <paramref name="other"/> without allocating managed strings.
    /// Compares byte content only (both null and empty views match an empty span).
    /// </summary>
    /// <param name="other">Expected UTF-8 byte sequence.</param>
    /// <returns><see langword="true"/> if the viewed byte sequence equals <paramref name="other"/>.</returns>
    public bool SequenceEqual(ReadOnlySpan<byte> other)
    {
        return Bytes.SequenceEqual(other);
    }
#endif

    /// <summary>
    /// Compares the viewed byte content against <paramref name="other"/> without allocating managed memory.
    /// Compares byte content only (both null and empty views match an empty array).
    /// </summary>
    /// <param name="other">Expected UTF-8 byte array.</param>
    /// <returns><see langword="true"/> if the viewed byte sequence equals <paramref name="other"/>.</returns>
    public unsafe bool SequenceEqual(byte[] other)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(other);
        return Bytes.SequenceEqual(other);
#else
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }

        if (Length != other.Length)
        {
            return false;
        }

        var raw = (byte*)Pointer;
        for (var i = 0; i < Length; i++)
        {
            if (raw[i] != other[i])
            {
                return false;
            }
        }

        return true;
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Copies the viewed bytes into <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">Destination span.</param>
    public void CopyTo(Span<byte> destination)
    {
        Bytes.CopyTo(destination);
    }

    /// <summary>
    /// Attempts to copy the viewed bytes into <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">Destination span.</param>
    /// <returns><see langword="true"/> if the bytes fit and were copied.</returns>
    public bool TryCopyTo(Span<byte> destination)
    {
        return Bytes.TryCopyTo(destination);
    }
#endif

    /// <summary>
    /// Explicitly materializes the borrowed UTF-8 bytes into a managed <see cref="string"/>,
    /// returning <see langword="null"/> when <see cref="IsNull"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="throwOnInvalidBytes">
    /// When <see langword="true"/> (default), throws <see cref="DecoderFallbackException"/> on malformed UTF-8 sequences;
    /// when <see langword="false"/>, replaces invalid sequences with U+FFFD.
    /// </param>
    /// <returns>The decoded string, <see cref="string.Empty"/> for non-null empty buffers, or <see langword="null"/> when <see cref="IsNull"/>.</returns>
    public unsafe string? ToStringOrNull(bool throwOnInvalidBytes = true)
    {
        if (IsNull)
        {
            return null;
        }

        if (Length == 0)
        {
            return string.Empty;
        }

        return (throwOnInvalidBytes ? _strictUtf8 : Encoding.UTF8).GetString((byte*)Pointer, Length);
    }

    /// <summary>
    /// Explicitly materializes the borrowed UTF-8 bytes into a non-null managed <see cref="string"/>
    /// (returning <see cref="string.Empty"/> for both null and zero-length views).
    /// </summary>
    /// <param name="throwOnInvalidBytes">
    /// When <see langword="true"/> (default), throws <see cref="DecoderFallbackException"/> on malformed UTF-8 sequences;
    /// when <see langword="false"/>, replaces invalid sequences with U+FFFD.
    /// </param>
    /// <returns>The decoded managed string.</returns>
    public string ToManagedString(bool throwOnInvalidBytes = true)
    {
        return ToStringOrNull(throwOnInvalidBytes) ?? string.Empty;
    }

    /// <summary>
    /// Copies the borrowed native bytes into a newly allocated managed byte array.
    /// </summary>
    /// <returns>A managed byte array containing a copy of the viewed bytes.</returns>
    public byte[] ToArray()
    {
        if (Length == 0)
        {
            return Array.Empty<byte>();
        }

#if NET10_0_OR_GREATER
        return Bytes.ToArray();
#else
        var copy = new byte[Length];
        Marshal.Copy(Pointer, copy, 0, Length);
        return copy;
#endif
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return ToManagedString(throwOnInvalidBytes: false);
    }

    /// <inheritdoc />
    public override unsafe int GetHashCode()
    {
        if (IsNull)
        {
            return 0;
        }

        unchecked
        {
            var hash = 2166136261u;
            var raw = (byte*)Pointer;
            for (var i = 0; i < Length; i++)
            {
                hash = (hash ^ raw[i]) * 16777619u;
            }

            return (int)hash;
        }
    }
}
