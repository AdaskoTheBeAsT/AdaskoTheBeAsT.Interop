using System;
using System.Collections.Generic;
using System.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal static class SyntheticPeBuilder
{
    private const uint SectionRva = 0x1000u;
    private const int SectionFileOffset = 0x200;
    private const int SectionSize = 0x1000;
    private const uint DefaultPe32ImageBase = 0x10000000u;
    private const ulong DefaultPe32PlusImageBase = 0x0000000180000000ul;

    internal static byte[] BuildWithOrdinaryImports(
        IReadOnlyList<SyntheticImportDescriptorSpec> descriptors,
        bool isPe32Plus = false)
    {
        var image = CreateBaseImage(isPe32Plus, out var dataDirOffset);
        var cursor = 0;

        var descTableOffset = cursor;
        cursor += (descriptors.Count + 1) * 20;

        var thunkEntrySize = isPe32Plus ? 8 : 4;
        for (var d = 0; d < descriptors.Count; d++)
        {
            var spec = descriptors[d];
            var dllNameRva = WriteAsciiZ(image, ref cursor, spec.ModuleName);
            Align(ref cursor, thunkEntrySize);

            var intOffset = cursor;
            cursor += (spec.Thunks.Count + 1) * thunkEntrySize;
            var iatOffset = cursor;
            cursor += (spec.Thunks.Count + 1) * thunkEntrySize;

            for (var t = 0; t < spec.Thunks.Count; t++)
            {
                var (hint, name, ordinal) = spec.Thunks[t];
                if (name is not null)
                {
                    Align(ref cursor, 2);
                    var ibnRva = SectionRva + (uint)cursor;
                    WriteUInt16(image, SectionFileOffset + cursor, hint);
                    cursor += 2;
                    _ = WriteAsciiZ(image, ref cursor, name);

                    WriteThunk(image, SectionFileOffset + intOffset + (t * thunkEntrySize), ibnRva, isPe32Plus);
                    WriteThunk(image, SectionFileOffset + iatOffset + (t * thunkEntrySize), ibnRva, isPe32Plus);
                }
                else
                {
                    var ordFlag = isPe32Plus ? (0x8000000000000000ul | ordinal) : (0x80000000ul | ordinal);
                    WriteThunk(image, SectionFileOffset + intOffset + (t * thunkEntrySize), ordFlag, isPe32Plus);
                    WriteThunk(image, SectionFileOffset + iatOffset + (t * thunkEntrySize), ordFlag, isPe32Plus);
                }
            }

            var descPos = SectionFileOffset + descTableOffset + (d * 20);
            WriteUInt32(image, descPos + 0, SectionRva + (uint)intOffset);
            WriteUInt32(image, descPos + 12, dllNameRva);
            WriteUInt32(image, descPos + 16, SectionRva + (uint)iatOffset);
        }

        // DataDirectory[1] = Import Table
        WriteUInt32(image, dataDirOffset + (1 * 8), SectionRva + (uint)descTableOffset);
        WriteUInt32(image, dataDirOffset + (1 * 8) + 4, (uint)((descriptors.Count + 1) * 20));
        return image;
    }

    internal static byte[] BuildWithDelayImports(
        IReadOnlyList<SyntheticImportDescriptorSpec> descriptors,
        uint attributes,
        bool isPe32Plus = false,
        uint imageBase32 = DefaultPe32ImageBase,
        uint? overrideBadDllNameValue = null)
    {
        var image = CreateBaseImage(isPe32Plus, out var dataDirOffset, imageBase32);
        var useVa = attributes == 0u;
        var cursor = 0;

        var descTableOffset = cursor;
        cursor += (descriptors.Count + 1) * 32;

        var thunkEntrySize = isPe32Plus ? 8 : 4;
        for (var d = 0; d < descriptors.Count; d++)
        {
            var spec = descriptors[d];
            var dllNameRva = WriteAsciiZ(image, ref cursor, spec.ModuleName);
            Align(ref cursor, thunkEntrySize);

            var intOffset = cursor;
            cursor += (spec.Thunks.Count + 1) * thunkEntrySize;
            var iatOffset = cursor;
            cursor += (spec.Thunks.Count + 1) * thunkEntrySize;

            for (var t = 0; t < spec.Thunks.Count; t++)
            {
                var (hint, name, ordinal) = spec.Thunks[t];
                if (name is not null)
                {
                    Align(ref cursor, 2);
                    var ibnRva = SectionRva + (uint)cursor;
                    WriteUInt16(image, SectionFileOffset + cursor, hint);
                    cursor += 2;
                    _ = WriteAsciiZ(image, ref cursor, name);

                    var entryValue = useVa ? (ulong)imageBase32 + ibnRva : ibnRva;
                    WriteThunk(image, SectionFileOffset + intOffset + (t * thunkEntrySize), entryValue, isPe32Plus);
                    WriteThunk(image, SectionFileOffset + iatOffset + (t * thunkEntrySize), entryValue, isPe32Plus);
                }
                else
                {
                    var ordFlag = isPe32Plus ? (0x8000000000000000ul | ordinal) : (0x80000000ul | ordinal);
                    WriteThunk(image, SectionFileOffset + intOffset + (t * thunkEntrySize), ordFlag, isPe32Plus);
                    WriteThunk(image, SectionFileOffset + iatOffset + (t * thunkEntrySize), ordFlag, isPe32Plus);
                }
            }

            var descPos = SectionFileOffset + descTableOffset + (d * 32);
            var dllField = overrideBadDllNameValue ?? (useVa ? imageBase32 + dllNameRva : dllNameRva);
            var iatField = useVa ? imageBase32 + SectionRva + (uint)iatOffset : SectionRva + (uint)iatOffset;
            var intField = useVa ? imageBase32 + SectionRva + (uint)intOffset : SectionRva + (uint)intOffset;

            WriteUInt32(image, descPos + 0, attributes);
            WriteUInt32(image, descPos + 4, dllField);
            WriteUInt32(image, descPos + 12, iatField);
            WriteUInt32(image, descPos + 16, intField);
        }

        // DataDirectory[13] = Delay Import Table
        WriteUInt32(image, dataDirOffset + (13 * 8), SectionRva + (uint)descTableOffset);
        WriteUInt32(image, dataDirOffset + (13 * 8) + 4, (uint)((descriptors.Count + 1) * 32));
        return image;
    }

    private static byte[] CreateBaseImage(
        bool isPe32Plus,
        out int dataDirOffset,
        uint imageBase32 = DefaultPe32ImageBase)
    {
        var image = new byte[SectionFileOffset + SectionSize];

        // DOS header
        WriteUInt16(image, 0, 0x5A4D);
        const int peOffset = 0x80;
        WriteUInt32(image, 0x3C, peOffset);

        // PE signature + COFF header
        WriteUInt32(image, peOffset, 0x00004550);
        const int coffOffset = peOffset + 4;
        var optHeaderSize = (ushort)(isPe32Plus ? 240 : 224);
        WriteUInt16(image, coffOffset + 0, isPe32Plus ? PeMachine.Amd64 : PeMachine.I386);
        WriteUInt16(image, coffOffset + 2, 1); // NumberOfSections
        WriteUInt32(image, coffOffset + 4, 0x65000000u); // TimeDateStamp
        WriteUInt16(image, coffOffset + 16, optHeaderSize);
        WriteUInt16(image, coffOffset + 18, 0x2102); // DLL | EXECUTABLE_IMAGE | 32BIT_MACHINE

        // Optional header
        const int optOffset = coffOffset + 20;
        WriteUInt16(image, optOffset + 0, (ushort)(isPe32Plus ? 0x020B : 0x010B));
        if (isPe32Plus)
        {
            WriteUInt64(image, optOffset + 24, DefaultPe32PlusImageBase);
        }
        else
        {
            WriteUInt32(image, optOffset + 28, imageBase32);
        }

        WriteUInt32(image, optOffset + 32, 0x1000u); // SectionAlignment
        WriteUInt32(image, optOffset + 36, 0x200u); // FileAlignment
        WriteUInt16(image, optOffset + 40, 6); // MajorOperatingSystemVersion
        WriteUInt16(image, optOffset + 48, 6); // MajorSubsystemVersion
        WriteUInt32(image, optOffset + 56, 0x2000u); // SizeOfImage
        WriteUInt32(image, optOffset + 60, SectionFileOffset); // SizeOfHeaders
        WriteUInt16(image, optOffset + 68, 3); // Windows CUI subsystem

        var numRvaOffset = isPe32Plus ? optOffset + 108 : optOffset + 92;
        dataDirOffset = isPe32Plus ? optOffset + 112 : optOffset + 96;
        WriteUInt32(image, numRvaOffset, 16u);

        // Single .rdata section header
        var sectionHeaderOffset = optOffset + optHeaderSize;
        Encoding.ASCII.GetBytes(".rdata").CopyTo(image, sectionHeaderOffset);
        WriteUInt32(image, sectionHeaderOffset + 8, SectionSize); // VirtualSize
        WriteUInt32(image, sectionHeaderOffset + 12, SectionRva); // VirtualAddress
        WriteUInt32(image, sectionHeaderOffset + 16, SectionSize); // SizeOfRawData
        WriteUInt32(image, sectionHeaderOffset + 20, SectionFileOffset); // PointerToRawData
        WriteUInt32(image, sectionHeaderOffset + 36, 0x40000040u); // Readable initialized data section.

        return image;
    }

    private static uint WriteAsciiZ(byte[] image, ref int cursor, string text)
    {
        var rva = SectionRva + (uint)cursor;
        var bytes = Encoding.ASCII.GetBytes(text);
        bytes.CopyTo(image, SectionFileOffset + cursor);
        cursor += bytes.Length + 1;
        return rva;
    }

    private static void Align(ref int cursor, int alignment)
    {
        var rem = cursor % alignment;
        if (rem != 0)
        {
            cursor += alignment - rem;
        }
    }

    private static void WriteThunk(byte[] image, int offset, ulong value, bool isPe32Plus)
    {
        if (isPe32Plus)
        {
            WriteUInt64(image, offset, value);
        }
        else
        {
            WriteUInt32(image, offset, (uint)value);
        }
    }

    private static void WriteUInt16(byte[] buffer, int offset, ushort value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
    }

    private static void WriteUInt32(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
        buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
    }

    private static void WriteUInt64(byte[] buffer, int offset, ulong value)
    {
        WriteUInt32(buffer, offset, (uint)(value & 0xFFFFFFFFu));
        WriteUInt32(buffer, offset + 4, (uint)(value >> 32));
    }
}
