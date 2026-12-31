using System;
using System.Globalization;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Provides checked length, size-multiplication, and native pointer-range validation helpers shared across unmanaged bindings.
/// </summary>
public static class NativeMemoryValidation
{
    /// <summary>
    /// Converts a native unsigned length to a signed 32-bit integer, throwing <see cref="OverflowException"/>
    /// when <paramref name="value"/> exceeds <see cref="int.MaxValue"/>.
    /// </summary>
    /// <param name="value">Unsigned native length.</param>
    /// <returns>The validated 32-bit signed length.</returns>
    public static int CheckedToInt32(nuint value)
    {
        if (value > (nuint)int.MaxValue)
        {
            throw new OverflowException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Native length {0} exceeds maximum supported 32-bit signed length ({1}).",
                    (ulong)value,
                    int.MaxValue));
        }

        return (int)value;
    }

    /// <summary>
    /// Multiplies <paramref name="count"/> by <paramref name="elementSize"/> using checked native unsigned arithmetic.
    /// </summary>
    /// <param name="count">Number of elements.</param>
    /// <param name="elementSize">Byte size per element.</param>
    /// <returns>The checked product in bytes.</returns>
    public static nuint CheckedMultiply(
        nuint count,
        nuint elementSize)
    {
        return checked(count * elementSize);
    }

    /// <summary>
    /// Computes <c>count * elementSize</c> as a non-negative 32-bit allocation byte count, rejecting negative inputs
    /// with <see cref="ArgumentOutOfRangeException"/> and arithmetic overflow with <see cref="OverflowException"/>.
    /// </summary>
    /// <param name="count">Non-negative element count.</param>
    /// <param name="elementSize">Non-negative byte size per element.</param>
    /// <returns>The checked total byte count.</returns>
    public static int CheckedAllocationByteCount(
        int count,
        int elementSize)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Element count must be non-negative.");
        }

        if (elementSize < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elementSize),
                elementSize,
                "Element size must be non-negative.");
        }

        return checked(count * elementSize);
    }

    /// <summary>
    /// Reserves space for a trailing NUL byte using checked arithmetic.
    /// </summary>
    /// <param name="payloadByteCount">Non-negative encoded payload byte count excluding terminator.</param>
    /// <returns><c>payloadByteCount + 1</c>.</returns>
    public static int CheckedNullTerminatedByteCount(int payloadByteCount)
    {
        if (payloadByteCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payloadByteCount),
                payloadByteCount,
                "Payload byte count must be non-negative.");
        }

        return checked(payloadByteCount + 1);
    }

    /// <summary>
    /// Validates a native pointer and unsigned byte length pair, rejecting a null pointer with a positive length
    /// and lengths exceeding <see cref="int.MaxValue"/>.
    /// </summary>
    /// <param name="pointer">Native buffer pointer (<c>0</c> is valid only when <paramref name="byteLength"/> is <c>0</c>).</param>
    /// <param name="byteLength">Unsigned buffer length in bytes.</param>
    /// <returns>The validated 32-bit signed length.</returns>
    public static int ValidatePointerAndLength(
        nint pointer,
        nuint byteLength)
    {
        if (pointer == 0 && byteLength != 0)
        {
            throw new ArgumentException(
                "A null native pointer cannot have a positive byte length.",
                nameof(pointer));
        }

        return CheckedToInt32(byteLength);
    }

    /// <summary>
    /// Validates a native pointer and signed byte length pair, rejecting negative lengths and null pointers with positive lengths.
    /// </summary>
    /// <param name="pointer">Native buffer pointer (<c>0</c> is valid only when <paramref name="byteLength"/> is <c>0</c>).</param>
    /// <param name="byteLength">Non-negative buffer length in bytes.</param>
    public static void ValidatePointerAndLength(
        nint pointer,
        int byteLength)
    {
        if (byteLength < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(byteLength),
                byteLength,
                "Native byte length must be non-negative.");
        }

        if (pointer == 0 && byteLength > 0)
        {
            throw new ArgumentException(
                "A null native pointer cannot have a positive byte length.",
                nameof(pointer));
        }
    }
}
