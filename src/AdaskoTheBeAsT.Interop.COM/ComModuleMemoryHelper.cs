using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.COM;

#pragma warning disable MA0012 // BadImageFormatException is the documented contract for mapped PE verification failures.
#pragma warning disable SA1121 // Match IntPtr signatures across Windows COM memory helpers.

internal static class ComModuleMemoryHelper
{
    private const ushort DosSignature = 0x5A4D;
    private const uint PeSignature = 0x00004550;
    private const ushort Pe32Magic = 0x010B;
    private const ushort Pe32PlusMagic = 0x020B;
    private const int DosHeaderSize = 64;
    private const int CoffHeaderSize = 20;
    private const int SectionHeaderSize = 40;
    private const int MaxSections = 96;
    private const uint ImageScnMemExecute = 0x20000000;
    private const uint ImageScnMemWrite = 0x80000000;
    private const byte X86MovEaxAbs32Opcode = 0xA1;
    private const int Vb5HeaderSignature = 0x21354256;
    private const uint PageWriteCopy = 0x08;
    private const uint PageGuard = 0x100;
    private const string ZeroModuleHandleMessage = "Module handle cannot be zero.";

    internal static int ReleaseStaticInterfaceSlots(
        IntPtr moduleHandle,
        uint[] rvas)
    {
        ThrowHelper.ThrowIfNull(rvas, nameof(rvas));
        return ReleaseStaticInterfaceSlotsCore(moduleHandle, rvas, rvas.Length);
    }

#if NET10_0_OR_GREATER
    internal static int ReleaseStaticInterfaceSlots(
        IntPtr moduleHandle,
        ReadOnlySpan<uint> rvas)
    {
        EnsureWindowsPlatform();
        ValidateLoadedNonProtectedModule(moduleHandle, "release static interface slots in");
        var layout = InspectMappedModuleLayout(moduleHandle);
        if (rvas.IsEmpty)
        {
            return 0;
        }

        for (var i = 0; i < rvas.Length; i++)
        {
            ValidateWritableSlotRva(layout, rvas[i], nameof(ReleaseStaticInterfaceSlots));
        }

        var released = 0;
        for (var i = 0; i < rvas.Length; i++)
        {
            var previous = ExchangePointerSlot(AddRva(moduleHandle, rvas[i]), IntPtr.Zero);
            if (previous != IntPtr.Zero)
            {
                _ = Marshal.Release(previous);
                released++;
            }
        }

        return released;
    }
#endif

    internal static IntPtr RedirectVb6DeclareCacheSlot(
        IntPtr moduleHandle,
        uint dllNameRva,
        string expectedDllName,
        uint procNameRva,
        string expectedProcName,
        uint thunkRva,
        IntPtr replacementFunction)
    {
        EnsureWindowsPlatform();
        ValidateVb6RedirectArguments(
            moduleHandle,
            dllNameRva,
            expectedDllName,
            procNameRva,
            expectedProcName,
            thunkRva,
            replacementFunction);
        ValidateLoadedNonProtectedModule(moduleHandle, "redirect VB6 Declare cache slot in");
        return RedirectVb6DeclareCacheSlotAtBase(
            moduleHandle,
            dllNameRva,
            expectedDllName,
            procNameRva,
            expectedProcName,
            thunkRva,
            replacementFunction);
    }

    internal static IntPtr RedirectVb6DeclareCacheSlotAtBase(
        IntPtr moduleBase,
        uint dllNameRva,
        string expectedDllName,
        uint procNameRva,
        string expectedProcName,
        uint thunkRva,
        IntPtr replacementFunction)
    {
        if (IntPtr.Size != 4)
        {
            throw new PlatformNotSupportedException(
                "RedirectVb6DeclareCacheSlot is only supported in 32-bit (x86) Windows processes for PE32 VB6 modules.");
        }

        var layout = InspectMappedModuleLayout(moduleBase);
        if (layout.IsPe32Plus)
        {
            throw new BadImageFormatException("RedirectVb6DeclareCacheSlot requires a 32-bit PE32 module.");
        }

        VerifyMappedNullTerminatedAscii(moduleBase, layout, dllNameRva, expectedDllName, nameof(expectedDllName));
        VerifyMappedNullTerminatedAscii(moduleBase, layout, procNameRva, expectedProcName, nameof(expectedProcName));

        _ = FindContainingSection(layout, thunkRva, 5);
        var thunkAddress = AddRva(moduleBase, thunkRva);
        var opcode = Marshal.ReadByte(thunkAddress, 0);
        if (opcode != X86MovEaxAbs32Opcode)
        {
            throw new BadImageFormatException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Unexpected VB6 Declare thunk opcode 0x{0:X2} at RVA 0x{1:X}; expected 0xA1 (mov eax, [slot]).",
                    opcode,
                    thunkRva));
        }

        var slotVa = unchecked((uint)Marshal.ReadInt32(thunkAddress, 1));
        var baseVa = unchecked((uint)moduleBase.ToInt32());
        if (slotVa < baseVa
            || (ulong)(slotVa - baseVa) + 4UL > layout.SizeOfImage)
        {
            throw new BadImageFormatException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Resolved VB6 Declare cache slot address 0x{0:X8} lies outside mapped module bounds.",
                    slotVa));
        }

        var slotRva = slotVa - baseVa;
        ValidateWritableSlotRva(layout, slotRva, nameof(RedirectVb6DeclareCacheSlot));
        return ExchangePointerSlot(AddRva(moduleBase, slotRva), replacementFunction);
    }

    internal static bool ResetVb6ApartmentScratchRanges(
        IntPtr moduleHandle,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ComModuleMemoryRange[] ranges)
    {
        EnsureWindowsPlatform();
        ThrowHelper.ThrowIfNull(ranges, nameof(ranges));
        ValidateLoadedNonProtectedModule(moduleHandle, "reset VB6 apartment scratch ranges in");
        return ResetVb6ApartmentScratchRangesAtBase(
            moduleHandle,
            vbHeaderRva,
            apartmentOffsetImportRva,
            apartmentKeyRva,
            ranges,
            requireX86Process: true,
            invokeApartmentOffset: InvokeVb6ApartmentOffset);
    }

#if NET10_0_OR_GREATER
    internal static bool ResetVb6ApartmentScratchRanges(
        IntPtr moduleHandle,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ReadOnlySpan<ComModuleMemoryRange> ranges)
    {
        EnsureWindowsPlatform();
        ValidateLoadedNonProtectedModule(moduleHandle, "reset VB6 apartment scratch ranges in");
        return ResetVb6ApartmentScratchRangesAtBase(
            moduleHandle,
            vbHeaderRva,
            apartmentOffsetImportRva,
            apartmentKeyRva,
            ranges.ToArray(),
            requireX86Process: true,
            invokeApartmentOffset: InvokeVb6ApartmentOffset);
    }
#endif

    internal static bool ResetVb6ApartmentScratchRangesAtBase(
        IntPtr moduleBase,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ComModuleMemoryRange[] ranges,
        bool requireX86Process,
        Func<IntPtr, IntPtr, IntPtr> invokeApartmentOffset)
    {
        ThrowHelper.ThrowIfNull(invokeApartmentOffset, nameof(invokeApartmentOffset));
        ValidateVb6ScratchArguments(
            moduleBase,
            vbHeaderRva,
            apartmentOffsetImportRva,
            apartmentKeyRva,
            ranges);

        if (requireX86Process && IntPtr.Size != 4)
        {
            throw new PlatformNotSupportedException(
                "ResetVb6ApartmentScratchRanges is only supported in 32-bit (x86) Windows processes for PE32 VB6 modules.");
        }

        var layout = InspectMappedModuleLayout(moduleBase);
        if (layout.IsPe32Plus)
        {
            throw new BadImageFormatException("ResetVb6ApartmentScratchRanges requires a 32-bit PE32 module.");
        }

        _ = FindContainingSection(layout, vbHeaderRva, sizeof(int));
        if (Marshal.ReadInt32(AddRva(moduleBase, vbHeaderRva)) != Vb5HeaderSignature)
        {
            return false;
        }

        for (var i = 0; i < ranges.Length; i++)
        {
            ValidateWritableRangeRva(layout, ranges[i].Rva, ranges[i].Length, nameof(ResetVb6ApartmentScratchRanges));
        }

        _ = FindContainingSection(layout, apartmentOffsetImportRva, IntPtr.Size);
        _ = FindContainingSection(layout, apartmentKeyRva, sizeof(int));

        var aptOffsetFnPtr = Marshal.ReadIntPtr(AddRva(moduleBase, apartmentOffsetImportRva));
        if (aptOffsetFnPtr == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "VB6 apartment offset import slot at RVA 0x{0:X} is null.",
                    apartmentOffsetImportRva));
        }

        var aptDelta = invokeApartmentOffset.Invoke(aptOffsetFnPtr, AddRva(moduleBase, apartmentKeyRva));
        ClearVb6ApartmentRanges(moduleBase, aptDelta, ranges);
        return true;
    }

    internal static void InstallShlwapiWideStringShims(
        IntPtr moduleHandle,
        uint strCpyWIatRva,
        uint strCatWIatRva,
        uint expectedPlaceholderIatRva)
    {
        EnsureWindowsPlatform();
        ValidateLoadedNonProtectedModule(moduleHandle, "install SHLWAPI wide-string shims in");
        InstallShlwapiWideStringShimsAtBase(
            moduleHandle,
            strCpyWIatRva,
            strCatWIatRva,
            expectedPlaceholderIatRva);
    }

    internal static void InstallShlwapiWideStringShimsAtBase(
        IntPtr moduleBase,
        uint strCpyWIatRva,
        uint strCatWIatRva,
        uint expectedPlaceholderIatRva)
    {
        if (moduleBase == IntPtr.Zero)
        {
            throw new ArgumentException(ZeroModuleHandleMessage, nameof(moduleBase));
        }

        if (strCpyWIatRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(strCpyWIatRva), strCpyWIatRva, "StrCpyW IAT RVA must be non-zero.");
        }

        if (strCatWIatRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(strCatWIatRva), strCatWIatRva, "StrCatW IAT RVA must be non-zero.");
        }

        if (expectedPlaceholderIatRva == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expectedPlaceholderIatRva),
                expectedPlaceholderIatRva,
                "Expected placeholder IAT RVA must be non-zero.");
        }

        var layout = InspectMappedModuleLayout(moduleBase);
        _ = FindContainingSection(layout, expectedPlaceholderIatRva, IntPtr.Size);
        _ = FindContainingSection(layout, strCpyWIatRva, IntPtr.Size);
        _ = FindContainingSection(layout, strCatWIatRva, IntPtr.Size);

        var placeholderPtr = Marshal.ReadIntPtr(AddRva(moduleBase, expectedPlaceholderIatRva));
        if (placeholderPtr == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Expected SHLWAPI placeholder IAT slot at RVA 0x{0:X} is null.",
                    expectedPlaceholderIatRva));
        }

        WriteVerifiedProtectedPointerSlot(
            AddRva(moduleBase, strCpyWIatRva),
            strCpyWIatRva,
            placeholderPtr,
            ComWideStringShims.StrCpyWPointer);
        WriteVerifiedProtectedPointerSlot(
            AddRva(moduleBase, strCatWIatRva),
            strCatWIatRva,
            placeholderPtr,
            ComWideStringShims.StrCatWPointer);
    }

    internal static int ReleaseStaticInterfaceSlotsAtBase(
        IntPtr moduleBase,
        uint[] rvas,
        Action<IntPtr> releaseCallback)
    {
        var layout = InspectMappedModuleLayout(moduleBase);
        for (var i = 0; i < rvas.Length; i++)
        {
            ValidateWritableSlotRva(layout, rvas[i], nameof(ReleaseStaticInterfaceSlots));
        }

        var released = 0;
        for (var i = 0; i < rvas.Length; i++)
        {
            var previous = ExchangePointerSlot(AddRva(moduleBase, rvas[i]), IntPtr.Zero);
            if (previous != IntPtr.Zero)
            {
                releaseCallback?.Invoke(previous);
                released++;
            }
        }

        return released;
    }

    private static int ReleaseStaticInterfaceSlotsCore(
        IntPtr moduleHandle,
        uint[] rvas,
        int length)
    {
        EnsureWindowsPlatform();
        ValidateLoadedNonProtectedModule(moduleHandle, "release static interface slots in");
        var layout = InspectMappedModuleLayout(moduleHandle);
        if (length == 0)
        {
            return 0;
        }

        for (var i = 0; i < length; i++)
        {
            ValidateWritableSlotRva(layout, rvas[i], nameof(ReleaseStaticInterfaceSlots));
        }

        var released = 0;
        for (var i = 0; i < length; i++)
        {
            var previous = ExchangePointerSlot(AddRva(moduleHandle, rvas[i]), IntPtr.Zero);
            if (previous != IntPtr.Zero)
            {
                _ = Marshal.Release(previous);
                released++;
            }
        }

        return released;
    }

    private static void ValidateVb6RedirectArguments(
        IntPtr moduleHandle,
        uint dllNameRva,
        string expectedDllName,
        uint procNameRva,
        string expectedProcName,
        uint thunkRva,
        IntPtr replacementFunction)
    {
        if (moduleHandle == IntPtr.Zero)
        {
            throw new ArgumentException(ZeroModuleHandleMessage, nameof(moduleHandle));
        }

        if (dllNameRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dllNameRva), dllNameRva, "DLL name RVA must be non-zero.");
        }

        if (procNameRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(procNameRva), procNameRva, "Procedure name RVA must be non-zero.");
        }

        if (thunkRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(thunkRva), thunkRva, "Thunk RVA must be non-zero.");
        }

        ValidateAsciiLiteral(expectedDllName, nameof(expectedDllName));
        ValidateAsciiLiteral(expectedProcName, nameof(expectedProcName));

        if (replacementFunction == IntPtr.Zero)
        {
            throw new ArgumentException("Replacement function pointer cannot be zero.", nameof(replacementFunction));
        }
    }

    private static void ValidateAsciiLiteral(
        string value,
        string paramName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException("Expected ASCII string cannot be null or empty.", paramName);
        }

        foreach (var ch in value)
        {
            if (ch is >= (char)0x20 and <= (char)0x7E)
            {
                continue;
            }

            throw new ArgumentException(
                "Expected string must contain printable 7-bit ASCII characters only.",
                paramName);
        }
    }

    private static void ValidateLoadedNonProtectedModule(
        IntPtr moduleHandle,
        string operationDescription)
    {
        if (moduleHandle == IntPtr.Zero)
        {
            throw new ArgumentException(ZeroModuleHandleMessage, nameof(moduleHandle));
        }

        if (!NativeMethods.GetModuleHandleExFromAddress(
                NativeMethods.GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | NativeMethods.GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                moduleHandle,
                out var resolvedBase)
            || resolvedBase != moduleHandle)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Handle 0x{0:X} is not the base address of a loaded PE module.",
                    moduleHandle.ToInt64()),
                nameof(moduleHandle));
        }

        NanoServerOle2Shim.ValidateTargetModuleNotProtected(moduleHandle, operationDescription);
    }

    private static MappedModuleLayout InspectMappedModuleLayout(IntPtr baseAddress)
    {
        var committedHeaderBytes = QueryCommittedRegionLength(baseAddress);
        if (committedHeaderBytes < DosHeaderSize
            || ReadUInt16(baseAddress, 0) != DosSignature)
        {
            throw new BadImageFormatException("Mapped module is missing DOS 'MZ' signature.");
        }

        var peOffsetSigned = Marshal.ReadInt32(baseAddress, 0x3C);
        if (peOffsetSigned < DosHeaderSize
            || (ulong)peOffsetSigned + 4UL + CoffHeaderSize > committedHeaderBytes)
        {
            throw new BadImageFormatException("Mapped module has an out-of-range e_lfanew PE header offset.");
        }

        var peOffset = (uint)peOffsetSigned;
        if (ReadUInt32(baseAddress, peOffset) != PeSignature)
        {
            throw new BadImageFormatException("Mapped module is missing 'PE\\0\\0' signature.");
        }

        var coffOffset = peOffset + 4u;
        var sectionCount = ReadUInt16(baseAddress, coffOffset + 2u);
        var optionalHeaderSize = ReadUInt16(baseAddress, coffOffset + 16u);
        if (sectionCount is 0 or > MaxSections)
        {
            throw new BadImageFormatException(
                string.Format(CultureInfo.InvariantCulture, "Unsupported mapped PE section count {0}.", sectionCount));
        }

        var optOffset = coffOffset + (uint)CoffHeaderSize;
        var minOptSize = IntPtr.Size == 8 ? 112u : 96u;
        if (optionalHeaderSize < minOptSize
            || (ulong)optOffset + optionalHeaderSize > committedHeaderBytes)
        {
            throw new BadImageFormatException("Mapped PE optional header is truncated.");
        }

        var magic = ReadUInt16(baseAddress, optOffset);
        var isPe32Plus = magic switch
        {
            Pe32Magic => false,
            Pe32PlusMagic => true,
            _ => throw new BadImageFormatException(
                string.Format(CultureInfo.InvariantCulture, "Unsupported mapped PE optional header magic 0x{0:X4}.", magic)),
        };

        var sizeOfImage = ReadUInt32(baseAddress, optOffset + 56u);
        var sizeOfHeaders = ReadUInt32(baseAddress, optOffset + 60u);
        var sectionTableOffset = optOffset + optionalHeaderSize;
        var sectionTableEnd = (ulong)sectionTableOffset + ((ulong)sectionCount * SectionHeaderSize);
        if (sectionTableEnd > committedHeaderBytes
            || sectionTableEnd > sizeOfHeaders
            || sizeOfImage <= sizeOfHeaders)
        {
            throw new BadImageFormatException("Mapped PE section table exceeds header or image bounds.");
        }

        var sections = ParseSections(baseAddress, sectionTableOffset, sectionCount, sizeOfHeaders, sizeOfImage);
        return new MappedModuleLayout(isPe32Plus, sizeOfHeaders, sizeOfImage, sections);
    }

    private static MappedSection[] ParseSections(
        IntPtr baseAddress,
        uint sectionTableOffset,
        ushort sectionCount,
        uint sizeOfHeaders,
        uint sizeOfImage)
    {
        var sections = new MappedSection[sectionCount];
        for (var i = 0; i < sectionCount; i++)
        {
            var secOffset = sectionTableOffset + (uint)(i * SectionHeaderSize);
            var virtualSize = ReadUInt32(baseAddress, secOffset + 8u);
            var virtualAddress = ReadUInt32(baseAddress, secOffset + 12u);
            var sizeOfRawData = ReadUInt32(baseAddress, secOffset + 16u);
            var characteristics = ReadUInt32(baseAddress, secOffset + 36u);
            var mappedLength = virtualSize != 0 ? virtualSize : sizeOfRawData;

            if (virtualAddress < sizeOfHeaders
                || virtualAddress >= sizeOfImage
                || (ulong)virtualAddress + mappedLength > sizeOfImage)
            {
                throw new BadImageFormatException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Mapped section #{0} exceeds SizeOfImage bounds.",
                        i));
            }

            sections[i] = new MappedSection(virtualAddress, mappedLength, characteristics);
        }

        return sections;
    }

    private static void ValidateWritableSlotRva(
        MappedModuleLayout layout,
        uint rva,
        string operationName)
    {
        if (rva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rva), rva, "RVA must be non-zero.");
        }

        var section = FindContainingSection(layout, rva, IntPtr.Size);
        if ((section.Characteristics & ImageScnMemWrite) == 0
            || (section.Characteristics & ImageScnMemExecute) != 0)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} requires RVA range 0x{1:X}+0x{2:X} to reside in a writable non-executable section (.data/.bss); section characteristics are 0x{3:X8}.",
                    operationName,
                    rva,
                    IntPtr.Size,
                    section.Characteristics));
        }
    }

    private static MappedSection FindContainingSection(
        MappedModuleLayout layout,
        uint rva,
        int length)
    {
        if (rva < layout.SizeOfHeaders
            || length <= 0
            || (ulong)rva + (ulong)length > layout.SizeOfImage)
        {
            throw new BadImageFormatException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "RVA range 0x{0:X}+0x{1:X} falls outside mapped image bounds.",
                    rva,
                    length));
        }

        for (var i = 0; i < layout.Sections.Length; i++)
        {
            var sec = layout.Sections[i];
            if (sec.MappedLength == 0 || rva < sec.VirtualAddress)
            {
                continue;
            }

            var offset = (ulong)rva - sec.VirtualAddress;
            if (offset < sec.MappedLength && offset + (ulong)length <= sec.MappedLength)
            {
                return sec;
            }
        }

        throw new BadImageFormatException(
            string.Format(
                CultureInfo.InvariantCulture,
                "RVA range 0x{0:X}+0x{1:X} does not lie completely within a mapped PE section.",
                rva,
                length));
    }

    private static void VerifyMappedNullTerminatedAscii(
        IntPtr baseAddress,
        MappedModuleLayout layout,
        uint rva,
        string expected,
        string label)
    {
        var expectedBytes = Encoding.ASCII.GetBytes(expected);
        var totalLength = expectedBytes.Length + 1;
        _ = FindContainingSection(layout, rva, totalLength);

        var actual = new byte[totalLength];
        Marshal.Copy(AddRva(baseAddress, rva), actual, 0, totalLength);
        for (var i = 0; i < expectedBytes.Length; i++)
        {
            if (actual[i] != expectedBytes[i])
            {
                throw new BadImageFormatException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Mapped ASCII literal verification failed for {0} at RVA 0x{1:X}; expected '{2}'.",
                        label,
                        rva,
                        expected));
            }
        }

        if (actual[expectedBytes.Length] != 0)
        {
            throw new BadImageFormatException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Mapped ASCII literal for {0} at RVA 0x{1:X} is not NUL-terminated at expected length.",
                    label,
                    rva));
        }
    }

    private static ulong QueryCommittedRegionLength(IntPtr address)
    {
        var infoSize = (UIntPtr)Marshal.SizeOf<NativeMethods.MEMORY_BASIC_INFORMATION>();
        var queried = NativeMethods.VirtualQuery(address, out var mbi, infoSize);
        if (queried == UIntPtr.Zero || mbi.State != NativeMethods.MEM_COMMIT)
        {
            throw new BadImageFormatException("Module base address does not point to committed virtual memory.");
        }

        var offsetIntoRegion = (ulong)(address.ToInt64() - mbi.BaseAddress.ToInt64());
        var regionSize = IntPtr.Size == 8
            ? mbi.RegionSize.ToUInt64()
            : mbi.RegionSize.ToUInt32();
        return regionSize > offsetIntoRegion ? regionSize - offsetIntoRegion : 0UL;
    }

    private static ushort ReadUInt16(
        IntPtr baseAddress,
        uint rva)
    {
        return unchecked((ushort)Marshal.ReadInt16(AddRva(baseAddress, rva)));
    }

    private static uint ReadUInt32(
        IntPtr baseAddress,
        uint rva)
    {
        return unchecked((uint)Marshal.ReadInt32(AddRva(baseAddress, rva)));
    }

    private static IntPtr AddRva(
        IntPtr baseAddress,
        uint rva)
    {
        return IntPtr.Size == 8
            ? new IntPtr(checked(baseAddress.ToInt64() + rva))
            : new IntPtr(checked((int)(unchecked((uint)baseAddress.ToInt32()) + rva)));
    }

#pragma warning disable S6640 // Atomic pointer swap on a verified writable non-executable PE data slot.
    private static unsafe IntPtr ExchangePointerSlot(
        IntPtr slotAddress,
        IntPtr replacementValue)
    {
        return Interlocked.Exchange(ref *(IntPtr*)slotAddress.ToPointer(), replacementValue);
    }
#pragma warning restore S6640

    private static void ClearVb6ApartmentRanges(
        IntPtr moduleBase,
        IntPtr aptDelta,
        ComModuleMemoryRange[] ranges)
    {
        if (aptDelta == IntPtr.Zero)
        {
            for (var i = 0; i < ranges.Length; i++)
            {
                ZeroMemoryRange(AddRva(moduleBase, ranges[i].Rva), ranges[i].Length);
            }

            return;
        }

        var deltaBase = new IntPtr(checked(moduleBase.ToInt64() + aptDelta.ToInt64()));
        for (var i = 0; i < ranges.Length; i++)
        {
            var targetAddress = new IntPtr(checked(deltaBase.ToInt64() + ranges[i].Rva));
            ValidateCommittedWritableMemory(targetAddress, ranges[i].Length, nameof(ResetVb6ApartmentScratchRanges));
        }

        for (var i = 0; i < ranges.Length; i++)
        {
            var targetAddress = new IntPtr(checked(deltaBase.ToInt64() + ranges[i].Rva));
            ZeroMemoryRange(targetAddress, ranges[i].Length);
        }
    }

    private static void ValidateVb6ScratchArguments(
        IntPtr moduleBase,
        uint vbHeaderRva,
        uint apartmentOffsetImportRva,
        uint apartmentKeyRva,
        ComModuleMemoryRange[] ranges)
    {
        if (moduleBase == IntPtr.Zero)
        {
            throw new ArgumentException(ZeroModuleHandleMessage, nameof(moduleBase));
        }

        if (vbHeaderRva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(vbHeaderRva), vbHeaderRva, "VB5 header RVA must be non-zero.");
        }

        if (apartmentOffsetImportRva == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(apartmentOffsetImportRva),
                apartmentOffsetImportRva,
                "Apartment offset import RVA must be non-zero.");
        }

        if (apartmentKeyRva == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(apartmentKeyRva),
                apartmentKeyRva,
                "Apartment key RVA must be non-zero.");
        }

        if (ranges.Length == 0)
        {
            throw new ArgumentException("At least one memory range is required.", nameof(ranges));
        }

        for (var i = 0; i < ranges.Length; i++)
        {
            if (ranges[i].Rva == 0 || ranges[i].Length <= 0)
            {
                throw new ArgumentException(
                    "Every memory range must specify a non-zero RVA and positive length.",
                    nameof(ranges));
            }
        }
    }

    private static void ValidateWritableRangeRva(
        MappedModuleLayout layout,
        uint rva,
        int length,
        string operationName)
    {
        if (rva == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rva), rva, "RVA must be non-zero.");
        }

        var section = FindContainingSection(layout, rva, length);
        if ((section.Characteristics & ImageScnMemWrite) == 0
            || (section.Characteristics & ImageScnMemExecute) != 0)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} requires RVA range 0x{1:X}+0x{2:X} to reside in a writable non-executable section (.data/.bss); section characteristics are 0x{3:X8}.",
                    operationName,
                    rva,
                    length,
                    section.Characteristics));
        }
    }

    private static void ValidateCommittedWritableMemory(
        IntPtr address,
        int length,
        string operationName)
    {
        var infoSize = (UIntPtr)Marshal.SizeOf<NativeMethods.MEMORY_BASIC_INFORMATION>();
        var queried = NativeMethods.VirtualQuery(address, out var mbi, infoSize);
        if (queried == UIntPtr.Zero || mbi.State != NativeMethods.MEM_COMMIT)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} resolved target address 0x{1:X} outside committed virtual memory.",
                    operationName,
                    address.ToInt64()));
        }

        var baseProtect = mbi.Protect & 0xFFu;
        var isWritableNonExecutable = (mbi.Protect & PageGuard) == 0
            && (baseProtect == NativeMethods.PAGE_READWRITE || baseProtect == PageWriteCopy);
        if (!isWritableNonExecutable)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} resolved target address 0x{1:X} with non-writable or executable page protection 0x{2:X8}.",
                    operationName,
                    address.ToInt64(),
                    mbi.Protect));
        }

        var offsetIntoRegion = (ulong)(address.ToInt64() - mbi.BaseAddress.ToInt64());
        var regionSize = IntPtr.Size == 8
            ? mbi.RegionSize.ToUInt64()
            : mbi.RegionSize.ToUInt32();
        if (regionSize <= offsetIntoRegion || regionSize - offsetIntoRegion < (ulong)length)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} target range 0x{1:X}+0x{2:X} exceeds committed writable memory region.",
                    operationName,
                    address.ToInt64(),
                    length));
        }
    }

    private static void WriteVerifiedProtectedPointerSlot(
        IntPtr slotAddress,
        uint slotRva,
        IntPtr expectedPlaceholder,
        IntPtr replacementPointer)
    {
        var current = Marshal.ReadIntPtr(slotAddress);
        if (current == replacementPointer)
        {
            return;
        }

        if (current != expectedPlaceholder)
        {
            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "IAT slot at RVA 0x{0:X} holds unexpected pointer 0x{1:X}; expected placeholder 0x{2:X}.",
                    slotRva,
                    current.ToInt64(),
                    expectedPlaceholder.ToInt64()));
        }

        if (!NativeMethods.VirtualProtect(slotAddress, (UIntPtr)IntPtr.Size, NativeMethods.PAGE_READWRITE, out var previousProtect))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "VirtualProtect failed while updating IAT slot.");
        }

        try
        {
            _ = ExchangePointerSlot(slotAddress, replacementPointer);
        }
        finally
        {
            _ = NativeMethods.VirtualProtect(slotAddress, (UIntPtr)IntPtr.Size, previousProtect, out _);
        }
    }

#pragma warning disable S6640 // Verified stdcall function pointer invocation and writable memory zeroing.
    private static unsafe IntPtr InvokeVb6ApartmentOffset(
        IntPtr functionPointer,
        IntPtr keyAddress)
    {
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)functionPointer;
        return fn(keyAddress);
    }

    private static unsafe void ZeroMemoryRange(
        IntPtr address,
        int length)
    {
        var ptr = (byte*)address.ToPointer();
        for (var i = 0; i < length; i++)
        {
            ptr[i] = 0;
        }
    }
#pragma warning restore S6640

    private static void EnsureWindowsPlatform()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
#else
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
#endif
        {
            throw new PlatformNotSupportedException("ComModuleQuirks memory helpers are supported only on Windows.");
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct MappedSection(
        uint virtualAddress,
        uint mappedLength,
        uint characteristics)
    {
        public uint VirtualAddress { get; } = virtualAddress;

        public uint MappedLength { get; } = mappedLength;

        public uint Characteristics { get; } = characteristics;
    }

    private sealed class MappedModuleLayout(
        bool isPe32Plus,
        uint sizeOfHeaders,
        uint sizeOfImage,
        MappedSection[] sections)
    {
        public bool IsPe32Plus { get; } = isPe32Plus;

        public uint SizeOfHeaders { get; } = sizeOfHeaders;

        public uint SizeOfImage { get; } = sizeOfImage;

        public MappedSection[] Sections { get; } = sections;
    }
}
