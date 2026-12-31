using System;
#if NET10_0_OR_GREATER
using System.Buffers.Binary;
#endif
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.COM;

#pragma warning disable SA1121 // Match IntPtr signatures across COM marshaling helpers.
/// <summary>
/// Reads, writes, and releases contiguous buffers of 16-byte COM <c>VARIANT</c> slots
/// (<c>VT_EMPTY</c>, <c>VT_R8</c>, <c>VT_BSTR</c>) used by legacy 32-bit native/COM output structures.
/// </summary>
public static class ComVariantBuffer
{
    /// <summary>
    /// Byte size of a single 32-bit COM <c>VARIANT</c> record (16 bytes).
    /// </summary>
    public const int Variant32ByteSize = 16;

    /// <summary>
    /// Byte offset of the 8-byte payload union inside a 16-byte COM <c>VARIANT</c> record.
    /// </summary>
    public const int ValueOffset = 8;

    /// <summary>
    /// COM <c>VARTYPE</c> value for <c>VT_EMPTY</c>.
    /// </summary>
    public const ushort VtEmpty = 0;

    /// <summary>
    /// COM <c>VARTYPE</c> value for <c>VT_I4</c>.
    /// </summary>
    public const ushort VtI4 = 3;

    /// <summary>
    /// COM <c>VARTYPE</c> value for <c>VT_R8</c>.
    /// </summary>
    public const ushort VtR8 = 5;

    /// <summary>
    /// COM <c>VARTYPE</c> value for <c>VT_BSTR</c>.
    /// </summary>
    public const ushort VtBstr = 8;

    /// <summary>
    /// Reads the <c>VARTYPE</c> tag at zero-based slot <paramref name="index"/>.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The <c>VARTYPE</c> value stored in the slot.</returns>
    public static ushort GetVariantType(
        byte[] buffer,
        int index)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        return GetVariantType(buffer.AsSpan(), index);
#else
        var offset = ValidateSlotOffset(buffer.Length, index);
        return ReadUInt16LittleEndian(buffer, offset);
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Reads the <c>VARTYPE</c> tag at zero-based slot <paramref name="index"/>.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The <c>VARTYPE</c> value stored in the slot.</returns>
    public static ushort GetVariantType(
        ReadOnlySpan<byte> buffer,
        int index)
    {
        var offset = ValidateSlotOffset(buffer.Length, index);
        return BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort)));
    }
#endif

    /// <summary>
    /// Reads a <see cref="double"/> value from zero-based slot <paramref name="index"/>.
    /// Returns <c>0.0</c> when the slot holds a variant type other than <see cref="VtR8"/> or <see cref="VtEmpty"/>.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The slot's <see cref="double"/> value, or <c>0.0</c> for non-numeric slots.</returns>
    public static double GetDouble(
        byte[] buffer,
        int index)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        return GetDouble(buffer.AsSpan(), index);
#else
        var offset = ValidateSlotOffset(buffer.Length, index);
        var vt = ReadUInt16LittleEndian(buffer, offset);
        if (vt != VtR8 && vt != VtEmpty)
        {
            return 0D;
        }

        return ReadDoubleLittleEndian(buffer, offset + ValueOffset);
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Reads a <see cref="double"/> value from zero-based slot <paramref name="index"/>.
    /// Returns <c>0.0</c> when the slot holds a variant type other than <see cref="VtR8"/> or <see cref="VtEmpty"/>.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The slot's <see cref="double"/> value, or <c>0.0</c> for non-numeric slots.</returns>
    public static double GetDouble(
        ReadOnlySpan<byte> buffer,
        int index)
    {
        var offset = ValidateSlotOffset(buffer.Length, index);
        var vt = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort)));
        if (vt != VtR8 && vt != VtEmpty)
        {
            return 0D;
        }

        return BinaryPrimitives.ReadDoubleLittleEndian(buffer.Slice(offset + ValueOffset, sizeof(double)));
    }
#endif

    /// <summary>
    /// Writes a <c>VT_R8</c> <see cref="double"/> value into zero-based slot <paramref name="index"/>,
    /// freeing any <c>VT_BSTR</c> previously stored in that slot.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <param name="value">Double value to write.</param>
    public static void SetDouble(
        byte[] buffer,
        int index,
        double value)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        SetDouble(buffer.AsSpan(), index, value);
#else
        var offset = ValidateSlotOffset(buffer.Length, index);
        FreeExistingBstrInSlot(buffer, offset);
        Array.Clear(buffer, offset, Variant32ByteSize);
        WriteUInt16LittleEndian(buffer, offset, VtR8);
        WriteDoubleLittleEndian(buffer, offset + ValueOffset, value);
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Writes a <c>VT_R8</c> <see cref="double"/> value into zero-based slot <paramref name="index"/>,
    /// freeing any <c>VT_BSTR</c> previously stored in that slot.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <param name="value">Double value to write.</param>
    public static void SetDouble(
        Span<byte> buffer,
        int index,
        double value)
    {
        var offset = ValidateSlotOffset(buffer.Length, index);
        FreeExistingBstrInSlot(buffer, offset);
        buffer.Slice(offset, Variant32ByteSize).Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort)), VtR8);
        BinaryPrimitives.WriteDoubleLittleEndian(buffer.Slice(offset + ValueOffset, sizeof(double)), value);
    }
#endif

    /// <summary>
    /// Reads a <c>VT_BSTR</c> string from zero-based slot <paramref name="index"/>.
    /// Returns <see cref="string.Empty"/> when the slot is not <see cref="VtBstr"/> or holds a null pointer.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The marshaled string or <see cref="string.Empty"/>.</returns>
    public static string GetBstrString(
        byte[] buffer,
        int index)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        return GetBstrString(buffer.AsSpan(), index);
#else
        var offset = ValidateSlotOffset(buffer.Length, index);
        var vt = ReadUInt16LittleEndian(buffer, offset);
        if (vt != VtBstr)
        {
            return string.Empty;
        }

        var ptr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
        return ptr == IntPtr.Zero
            ? string.Empty
            : Marshal.PtrToStringUni(ptr) ?? string.Empty;
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Reads a <c>VT_BSTR</c> string from zero-based slot <paramref name="index"/>.
    /// Returns <see cref="string.Empty"/> when the slot is not <see cref="VtBstr"/> or holds a null pointer.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <returns>The marshaled string or <see cref="string.Empty"/>.</returns>
    public static string GetBstrString(
        ReadOnlySpan<byte> buffer,
        int index)
    {
        var offset = ValidateSlotOffset(buffer.Length, index);
        var vt = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort)));
        if (vt != VtBstr)
        {
            return string.Empty;
        }

        var ptr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
        return ptr == IntPtr.Zero
            ? string.Empty
            : Marshal.PtrToStringUni(ptr) ?? string.Empty;
    }
#endif

    /// <summary>
    /// Writes a <c>VT_BSTR</c> string into zero-based slot <paramref name="index"/>,
    /// freeing any <c>VT_BSTR</c> previously stored in that slot.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <param name="value">String value to allocate as a <c>BSTR</c>, or <see langword="null"/> for a null <c>BSTR</c>.</param>
    public static void SetBstrString(
        byte[] buffer,
        int index,
        string? value)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        SetBstrString(buffer.AsSpan(), index, value);
#else
        var offset = ValidateSlotOffset(buffer.Length, index);
        FreeExistingBstrInSlot(buffer, offset);
        Array.Clear(buffer, offset, Variant32ByteSize);
        WriteUInt16LittleEndian(buffer, offset, VtBstr);
        var bstr = value is not null ? Marshal.StringToBSTR(value) : IntPtr.Zero;
        WritePointerLittleEndian(buffer, offset + ValueOffset, bstr);
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Writes a <c>VT_BSTR</c> string into zero-based slot <paramref name="index"/>,
    /// freeing any <c>VT_BSTR</c> previously stored in that slot.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="index">Zero-based variant slot index.</param>
    /// <param name="value">String value to allocate as a <c>BSTR</c>, or <see langword="null"/> for a null <c>BSTR</c>.</param>
    public static void SetBstrString(
        Span<byte> buffer,
        int index,
        string? value)
    {
        var offset = ValidateSlotOffset(buffer.Length, index);
        FreeExistingBstrInSlot(buffer, offset);
        buffer.Slice(offset, Variant32ByteSize).Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort)), VtBstr);
        var bstr = value is not null ? Marshal.StringToBSTR(value) : IntPtr.Zero;
        WritePointerLittleEndian(buffer, offset + ValueOffset, bstr);
    }
#endif

    /// <summary>
    /// Frees every <c>VT_BSTR</c> slot in <paramref name="buffer"/> and zeroes each freed slot.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    public static void FreeBstrStrings(byte[] buffer)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
        FreeBstrStrings(buffer, buffer.Length / Variant32ByteSize);
    }

    /// <summary>
    /// Frees every <c>VT_BSTR</c> slot among the first <paramref name="variantCount"/> slots in <paramref name="buffer"/>
    /// and zeroes each freed slot.
    /// </summary>
    /// <param name="buffer">Contiguous buffer containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="variantCount">Number of 16-byte variant slots to inspect.</param>
    public static void FreeBstrStrings(
        byte[] buffer,
        int variantCount)
    {
        ThrowHelper.ThrowIfNull(buffer, nameof(buffer));
#if NET10_0_OR_GREATER
        FreeBstrStrings(buffer.AsSpan(), variantCount);
#else
        ValidateVariantCount(buffer.Length, variantCount);
        for (var i = 0; i < variantCount; i++)
        {
            var offset = i * Variant32ByteSize;
            if (ReadUInt16LittleEndian(buffer, offset) != VtBstr)
            {
                continue;
            }

            var ptr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
            if (ptr != IntPtr.Zero)
            {
                Marshal.FreeBSTR(ptr);
            }

            Array.Clear(buffer, offset, Variant32ByteSize);
        }
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Frees every <c>VT_BSTR</c> slot in <paramref name="buffer"/> and zeroes each freed slot.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    public static void FreeBstrStrings(Span<byte> buffer)
        => FreeBstrStrings(buffer, buffer.Length / Variant32ByteSize);

    /// <summary>
    /// Frees every <c>VT_BSTR</c> slot among the first <paramref name="variantCount"/> slots in <paramref name="buffer"/>
    /// and zeroes each freed slot.
    /// </summary>
    /// <param name="buffer">Contiguous span containing 16-byte <c>VARIANT</c> records.</param>
    /// <param name="variantCount">Number of 16-byte variant slots to inspect.</param>
    public static void FreeBstrStrings(
        Span<byte> buffer,
        int variantCount)
    {
        ValidateVariantCount(buffer.Length, variantCount);
        for (var i = 0; i < variantCount; i++)
        {
            var offset = i * Variant32ByteSize;
            if (BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort))) != VtBstr)
            {
                continue;
            }

            var ptr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
            if (ptr != IntPtr.Zero)
            {
                Marshal.FreeBSTR(ptr);
            }

            buffer.Slice(offset, Variant32ByteSize).Clear();
        }
    }

    private static void FreeExistingBstrInSlot(
        ReadOnlySpan<byte> buffer,
        int offset)
    {
        if (BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset, sizeof(ushort))) != VtBstr)
        {
            return;
        }

        var existingPtr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
        if (existingPtr != IntPtr.Zero)
        {
            Marshal.FreeBSTR(existingPtr);
        }
    }

    private static IntPtr ReadPointerLittleEndian(
        ReadOnlySpan<byte> buffer,
        int offset)
    {
        return IntPtr.Size == 4
            ? new IntPtr(BinaryPrimitives.ReadInt32LittleEndian(buffer.Slice(offset, sizeof(int))))
            : new IntPtr(BinaryPrimitives.ReadInt64LittleEndian(buffer.Slice(offset, sizeof(long))));
    }

    private static void WritePointerLittleEndian(
        Span<byte> buffer,
        int offset,
        IntPtr value)
    {
        if (IntPtr.Size == 4)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(offset, sizeof(int)), value.ToInt32());
        }
        else
        {
            BinaryPrimitives.WriteInt64LittleEndian(buffer.Slice(offset, sizeof(long)), value.ToInt64());
        }
    }
#else
    private static void FreeExistingBstrInSlot(
        byte[] buffer,
        int offset)
    {
        if (ReadUInt16LittleEndian(buffer, offset) != VtBstr)
        {
            return;
        }

        var existingPtr = ReadPointerLittleEndian(buffer, offset + ValueOffset);
        if (existingPtr != IntPtr.Zero)
        {
            Marshal.FreeBSTR(existingPtr);
        }
    }

    private static ushort ReadUInt16LittleEndian(
        byte[] buffer,
        int offset)
        => unchecked((ushort)(buffer[offset] | (buffer[offset + 1] << 8)));

    private static void WriteUInt16LittleEndian(
        byte[] buffer,
        int offset,
        ushort value)
    {
        buffer[offset] = unchecked((byte)value);
        buffer[offset + 1] = unchecked((byte)(value >> 8));
    }

    private static int ReadInt32LittleEndian(
        byte[] buffer,
        int offset)
        => buffer[offset]
           | (buffer[offset + 1] << 8)
           | (buffer[offset + 2] << 16)
           | (buffer[offset + 3] << 24);

    private static void WriteInt32LittleEndian(
        byte[] buffer,
        int offset,
        int value)
    {
        buffer[offset] = unchecked((byte)value);
        buffer[offset + 1] = unchecked((byte)(value >> 8));
        buffer[offset + 2] = unchecked((byte)(value >> 16));
        buffer[offset + 3] = unchecked((byte)(value >> 24));
    }

    private static long ReadInt64LittleEndian(
        byte[] buffer,
        int offset)
    {
        var lo = unchecked((uint)ReadInt32LittleEndian(buffer, offset));
        var hi = unchecked((uint)ReadInt32LittleEndian(buffer, offset + 4));
        return unchecked((long)(((ulong)hi << 32) | lo));
    }

    private static void WriteInt64LittleEndian(
        byte[] buffer,
        int offset,
        long value)
    {
        WriteInt32LittleEndian(buffer, offset, unchecked((int)value));
        WriteInt32LittleEndian(buffer, offset + 4, unchecked((int)(value >> 32)));
    }

    private static double ReadDoubleLittleEndian(
        byte[] buffer,
        int offset)
        => BitConverter.Int64BitsToDouble(ReadInt64LittleEndian(buffer, offset));

    private static void WriteDoubleLittleEndian(
        byte[] buffer,
        int offset,
        double value)
        => WriteInt64LittleEndian(buffer, offset, BitConverter.DoubleToInt64Bits(value));

    private static IntPtr ReadPointerLittleEndian(
        byte[] buffer,
        int offset)
        => IntPtr.Size == 4
            ? new IntPtr(ReadInt32LittleEndian(buffer, offset))
            : new IntPtr(ReadInt64LittleEndian(buffer, offset));

    private static void WritePointerLittleEndian(
        byte[] buffer,
        int offset,
        IntPtr value)
    {
        if (IntPtr.Size == 4)
        {
            WriteInt32LittleEndian(buffer, offset, value.ToInt32());
        }
        else
        {
            WriteInt64LittleEndian(buffer, offset, value.ToInt64());
        }
    }
#endif

    private static int ValidateSlotOffset(
        int bufferLength,
        int index)
    {
        if (index < 0 || ((long)(index + 1) * Variant32ByteSize) > bufferLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                "Variant slot index falls outside the provided buffer.");
        }

        return index * Variant32ByteSize;
    }

    private static void ValidateVariantCount(
        int bufferLength,
        int variantCount)
    {
        if (variantCount < 0 || ((long)variantCount * Variant32ByteSize) > bufferLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(variantCount),
                variantCount,
                "Variant count exceeds the provided buffer capacity.");
        }
    }
}
#pragma warning restore SA1121
