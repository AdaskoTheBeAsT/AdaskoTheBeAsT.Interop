using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.COM;

#pragma warning disable S6640 // Required for unmanaged stdcall wide-string IAT shims (StrCpyW / StrCatW).
#pragma warning disable SA1121 // Match IntPtr signatures across COM shims.
internal static unsafe class ComWideStringShims
{
#if !NET10_0_OR_GREATER
    private static readonly WideStringBinaryOpDelegate StrCpyWDelegate = StrCpyWImpl;
    private static readonly WideStringBinaryOpDelegate StrCatWDelegate = StrCatWImpl;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr WideStringBinaryOpDelegate(IntPtr destination, IntPtr source);
#endif

    internal static IntPtr StrCpyWPointer
    {
        get
        {
#if NET10_0_OR_GREATER
            return (IntPtr)(delegate* unmanaged[Stdcall]<ushort*, ushort*, ushort*>)&StrCpyWEntry;
#else
            return Marshal.GetFunctionPointerForDelegate(StrCpyWDelegate);
#endif
        }
    }

    internal static IntPtr StrCatWPointer
    {
        get
        {
#if NET10_0_OR_GREATER
            return (IntPtr)(delegate* unmanaged[Stdcall]<ushort*, ushort*, ushort*>)&StrCatWEntry;
#else
            return Marshal.GetFunctionPointerForDelegate(StrCatWDelegate);
#endif
        }
    }

#if NET10_0_OR_GREATER
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static ushort* StrCpyWEntry(
        ushort* destination,
        ushort* source)
        => StrCpyWCore(destination, source);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static ushort* StrCatWEntry(
        ushort* destination,
        ushort* source)
        => StrCatWCore(destination, source);
#else
    private static IntPtr StrCpyWImpl(
        IntPtr destination,
        IntPtr source)
        => (IntPtr)StrCpyWCore((ushort*)destination.ToPointer(), (ushort*)source.ToPointer());

    private static IntPtr StrCatWImpl(
        IntPtr destination,
        IntPtr source)
        => (IntPtr)StrCatWCore((ushort*)destination.ToPointer(), (ushort*)source.ToPointer());
#endif

    private static ushort* StrCpyWCore(
        ushort* destination,
        ushort* source)
    {
        if (destination is null)
        {
            return null;
        }

        var dst = destination;
        if (source is not null)
        {
            while (true)
            {
                var ch = *source++;
                *dst++ = ch;
                if (ch == 0)
                {
                    break;
                }
            }
        }
        else
        {
            *dst = 0;
        }

        return destination;
    }

    private static ushort* StrCatWCore(
        ushort* destination,
        ushort* source)
    {
        if (destination is null)
        {
            return null;
        }

        var dst = destination;
        while (*dst != 0)
        {
            dst++;
        }

        if (source is not null)
        {
            while (true)
            {
                var ch = *source++;
                *dst++ = ch;
                if (ch == 0)
                {
                    break;
                }
            }
        }

        return destination;
    }
}
#pragma warning restore SA1121
#pragma warning restore S6640
