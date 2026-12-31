using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.COM;

/// <summary>
/// Describes a contiguous mapped PE module memory range identified by its Relative Virtual Address (RVA)
/// and byte length.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct ComModuleMemoryRange : IEquatable<ComModuleMemoryRange>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ComModuleMemoryRange"/> struct.
    /// </summary>
    /// <param name="rva">Non-zero Relative Virtual Address within the mapped PE module.</param>
    /// <param name="length">Positive byte length of the range.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="rva"/> is zero or <paramref name="length"/> is less than or equal to zero.
    /// </exception>
    public ComModuleMemoryRange(
        uint rva,
        int length)
    {
        if (rva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rva), rva, "RVA must be non-zero.");
        }

        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Length must be positive.");
        }

        Rva = rva;
        Length = length;
    }

    /// <summary>
    /// Gets the Relative Virtual Address (RVA) of the range.
    /// </summary>
    public uint Rva { get; }

    /// <summary>
    /// Gets the byte length of the range.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Determines whether two <see cref="ComModuleMemoryRange"/> values are equal.
    /// </summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> when both ranges have identical RVA and length.</returns>
    public static bool operator ==(ComModuleMemoryRange left, ComModuleMemoryRange right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="ComModuleMemoryRange"/> values differ.
    /// </summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> when the ranges differ.</returns>
    public static bool operator !=(ComModuleMemoryRange left, ComModuleMemoryRange right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(ComModuleMemoryRange other) => Rva == other.Rva && Length == other.Length;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ComModuleMemoryRange other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked
        {
            return ((int)Rva * 397) ^ Length;
        }
    }

    /// <inheritdoc/>
    public override string ToString() =>
        string.Format(CultureInfo.InvariantCulture, "0x{0:X}+0x{1:X}", Rva, Length);
}
