using System;
#if NET10_0_OR_GREATER
using System.Buffers;
#endif
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable S6640 // Wraps Win32 oleaut32 SysAllocStringByteLen/SysStringByteLen/SysFreeString over pinned buffers.

/// <summary>
/// Stack-bound RAII owner for an unmanaged Windows OLE/Delphi ANSI <c>BSTR</c> pointer allocated via
/// <c>oleaut32!SysAllocStringByteLen</c> (matching <see cref="UnmanagedType.AnsiBStr"/>) or returned from native code,
/// guaranteeing deterministic release via <c>oleaut32!SysFreeString</c> on disposal.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public ref struct ScopedAnsiBStr
{
    private const int ErrorOutOfMemoryHResult = unchecked((int)0x8007000E);

    private nint _pointer;

    private ScopedAnsiBStr(nint pointer)
    {
        _pointer = pointer;
    }

    /// <summary>
    /// Gets an empty <see cref="ScopedAnsiBStr"/> holding a null (<c>0</c>) pointer.
    /// </summary>
    public static ScopedAnsiBStr Null => default;

    /// <summary>
    /// Gets the owned unmanaged ANSI <c>BSTR</c> pointer, or <c>0</c> when null, detached, or disposed.
    /// </summary>
    public readonly nint Pointer => _pointer;

    /// <summary>
    /// Gets a value indicating whether the current ANSI <c>BSTR</c> pointer is null (<c>0</c>).
    /// </summary>
    public readonly bool IsNull => _pointer == 0;

    /// <summary>
    /// Gets the byte length prefix recorded in the owned ANSI <c>BSTR</c>, or <c>0</c> when <see cref="IsNull"/> is <see langword="true"/>.
    /// </summary>
    public readonly int ByteLength
    {
        get
        {
            if (_pointer == 0)
            {
                return 0;
            }

            EnsureWindows();
            return checked((int)WindowsNativeMethods.SysStringByteLen(_pointer));
        }
    }

    /// <summary>
    /// Allocates an unmanaged ANSI <c>BSTR</c> encoded with the active Windows ANSI code page (<c>CP_ACP</c>) from
    /// <paramref name="value"/> (or returns <see cref="Null"/> when <paramref name="value"/> is <see langword="null"/>).
    /// </summary>
    /// <param name="value">Optional managed string to encode and allocate as an ANSI <c>BSTR</c>.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), throws <see cref="System.Text.EncoderFallbackException"/> if any character
    /// cannot be represented cleanly in <c>CP_ACP</c> without best-fit substitution.
    /// </param>
    /// <returns>A <see cref="ScopedAnsiBStr"/> owning the allocated ANSI <c>BSTR</c>.</returns>
    public static unsafe ScopedAnsiBStr FromManaged(
        string? value,
        bool strict = true)
    {
        if (value is null)
        {
            return Null;
        }

        EnsureWindows();

        if (value.Length == 0)
        {
            return AllocateFromPointer(bytes: null, byteLength: 0);
        }

        fixed (char* src = value)
        {
            var byteCount = NativeByteString.MeasureAnsiCharsByteCount(src, value.Length, strict);
            if (byteCount <= NativeByteString.DefaultStackBufferByteLimit)
            {
                var stackBuf = stackalloc byte[byteCount];
                var written = NativeByteString.EncodeAnsiCharsToPointer(src, value.Length, stackBuf, byteCount, strict);
                return AllocateFromPointer(stackBuf, written);
            }

#if NET10_0_OR_GREATER
            var rented = ArrayPool<byte>.Shared.Rent(byteCount);
            try
            {
                fixed (byte* dst = rented)
                {
                    var written = NativeByteString.EncodeAnsiCharsToPointer(src, value.Length, dst, byteCount, strict);
                    return AllocateFromPointer(dst, written);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
#else
            var buffer = new byte[byteCount];
            fixed (byte* dst = buffer)
            {
                var written = NativeByteString.EncodeAnsiCharsToPointer(src, value.Length, dst, byteCount, strict);
                return AllocateFromPointer(dst, written);
            }
#endif
        }
    }

    /// <summary>
    /// Takes ownership of an existing unmanaged ANSI <c>BSTR</c> pointer (for example one returned by a Delphi or COM export).
    /// </summary>
    /// <param name="ansiBstrPointer">Unmanaged ANSI <c>BSTR</c> pointer, or <c>0</c> for <see cref="Null"/>.</param>
    /// <returns>A <see cref="ScopedAnsiBStr"/> that will free <paramref name="ansiBstrPointer"/> on disposal.</returns>
    public static ScopedAnsiBStr Attach(nint ansiBstrPointer)
    {
        return new ScopedAnsiBStr(ansiBstrPointer);
    }

    /// <summary>
    /// Decodes the owned ANSI <c>BSTR</c> using the active Windows ANSI code page (<c>CP_ACP</c>) to a managed
    /// <see cref="string"/>, or returns <see langword="null"/> when <see cref="IsNull"/> is <see langword="true"/>.
    /// </summary>
    /// <returns>The decoded managed string, or <see langword="null"/>.</returns>
    public readonly unsafe string? ToManagedString()
    {
        if (_pointer == 0)
        {
            return null;
        }

        EnsureWindows();
        var rawLength = WindowsNativeMethods.SysStringByteLen(_pointer);
        if (rawLength == 0)
        {
            return string.Empty;
        }

        var byteCount = checked((int)rawLength);
        return NativeByteString.DecodeAnsiPointer((byte*)_pointer, byteCount);
    }

    /// <summary>
    /// Releases ownership of the underlying ANSI <c>BSTR</c> pointer without freeing it and returns the pointer to the caller.
    /// </summary>
    /// <returns>The detached ANSI <c>BSTR</c> pointer, or <c>0</c>.</returns>
    public nint Detach()
    {
        var pointer = _pointer;
        _pointer = 0;
        return pointer;
    }

    /// <summary>
    /// Frees the owned ANSI <c>BSTR</c> via <c>oleaut32!SysFreeString</c> if non-null. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        var pointer = _pointer;
        if (pointer == 0)
        {
            return;
        }

        _pointer = 0;
        EnsureWindows();
        WindowsNativeMethods.SysFreeString(pointer);
    }

    private static unsafe ScopedAnsiBStr AllocateFromPointer(
        byte* bytes,
        int byteLength)
    {
        var allocated = WindowsNativeMethods.SysAllocStringByteLen(bytes, checked((uint)byteLength));
        if (allocated == 0)
        {
            Marshal.ThrowExceptionForHR(ErrorOutOfMemoryHResult);
        }

        return new ScopedAnsiBStr(allocated);
    }

    private static void EnsureWindows()
    {
        if (!NativeLoader.IsWindows())
        {
            throw new PlatformNotSupportedException("ScopedAnsiBStr requires Windows oleaut32.dll.");
        }
    }
}
#pragma warning restore S6640
