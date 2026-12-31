using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable SA1121

/// <summary>
/// Opaque, generation-guarded native callback token encoded in a pointer-sized integer (<see cref="nint"/>)
/// suitable for passing through <c>void*</c> native user-data parameters on both 32-bit x86 and 64-bit x64 processes.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="NativeCallbackToken"/> struct from an encoded native value.
/// </remarks>
/// <param name="value">Opaque pointer-sized token value (<c>0</c> represents <see cref="Invalid"/>).</param>
[StructLayout(LayoutKind.Sequential)]
public readonly struct NativeCallbackToken(nint value) : IEquatable<NativeCallbackToken>
{
    /// <summary>
    /// Gets the invalid sentinel token (<see cref="Value"/> is <c>0</c>).
    /// </summary>
    public static NativeCallbackToken Invalid => default;

    /// <summary>
    /// Gets the raw pointer-sized token value suitable for native <c>void*</c> user-data parameters.
    /// </summary>
    public nint Value { get; } = value;

    /// <summary>
    /// Gets a value indicating whether this token holds a non-zero encoded value.
    /// </summary>
    public bool IsValid => Value != 0;

    /// <summary>
    /// Gets the maximum number of concurrent slots encodable on the current process architecture.
    /// </summary>
    internal static int MaxSlotCapacity => IntPtr.Size == 8 ? int.MaxValue : 65536;

    /// <summary>
    /// Determines whether two tokens represent the same encoded value.
    /// </summary>
    /// <param name="left">Left token.</param>
    /// <param name="right">Right token.</param>
    /// <returns><see langword="true"/> when both tokens have identical raw values.</returns>
    public static bool operator ==(
        NativeCallbackToken left,
        NativeCallbackToken right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Determines whether two tokens represent different encoded values.
    /// </summary>
    /// <param name="left">Left token.</param>
    /// <param name="right">Right token.</param>
    /// <returns><see langword="true"/> when the tokens have different raw values.</returns>
    public static bool operator !=(
        NativeCallbackToken left,
        NativeCallbackToken right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Creates a <see cref="NativeCallbackToken"/> from an <see cref="IntPtr"/> native user-data pointer.
    /// </summary>
    /// <param name="value">Opaque native pointer value.</param>
    /// <returns>The reconstructed token.</returns>
    public static NativeCallbackToken FromIntPtr(IntPtr value)
    {
        return new NativeCallbackToken(value);
    }

    /// <summary>
    /// Converts this token to an <see cref="IntPtr"/> for native interop signatures.
    /// </summary>
    /// <returns>The raw native pointer value.</returns>
    public IntPtr ToIntPtr()
    {
        return Value;
    }

    /// <inheritdoc />
    public bool Equals(NativeCallbackToken other)
    {
        return Value == other.Value;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is NativeCallbackToken other && Equals(other);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "NativeCallbackToken(0x{0:X})",
            IntPtr.Size == 8 ? (ulong)Value : unchecked((uint)(int)Value));
    }

    internal static uint NextGeneration(uint currentGeneration)
    {
        if (IntPtr.Size == 8)
        {
            var next = unchecked(currentGeneration + 1u);
            return next == 0u ? 1u : next;
        }

        var next16 = (currentGeneration + 1u) & 0xFFFFu;
        return next16 == 0u ? 1u : next16;
    }

    internal static NativeCallbackToken Encode(
        int slotIndex,
        uint generation)
    {
        if (IntPtr.Size == 8)
        {
            var packed64 = ((ulong)generation << 32) | unchecked((uint)slotIndex);
            return new NativeCallbackToken(unchecked((nint)(long)packed64));
        }

        var packed32 = ((generation & 0xFFFFu) << 16) | (unchecked((uint)slotIndex) & 0xFFFFu);
        return new NativeCallbackToken(unchecked((nint)(int)packed32));
    }

    internal static bool TryDecode(
        NativeCallbackToken token,
        out int slotIndex,
        out uint generation)
    {
        if (token.Value == 0)
        {
            slotIndex = -1;
            generation = 0;
            return false;
        }

        if (IntPtr.Size == 8)
        {
            var packed64 = unchecked((ulong)(long)token.Value);
            slotIndex = unchecked((int)(uint)(packed64 & 0xFFFFFFFFUL));
            generation = (uint)(packed64 >> 32);
            return slotIndex >= 0 && generation != 0u;
        }

        var packed32 = unchecked((uint)(int)token.Value);
        slotIndex = (int)(packed32 & 0xFFFFu);
        generation = packed32 >> 16;
        return generation != 0u;
    }
}
