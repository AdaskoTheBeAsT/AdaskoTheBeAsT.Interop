using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound RAII owner for an unmanaged COM/OLE <c>BSTR</c> pointer allocated via
/// <see cref="Marshal.StringToBSTR(string?)"/> or returned from native code, guaranteeing deterministic
/// release via <see cref="Marshal.FreeBSTR(IntPtr)"/> on disposal.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public ref struct ScopedBStr
{
    private nint _pointer;

    private ScopedBStr(nint pointer)
    {
        _pointer = pointer;
    }

    /// <summary>
    /// Gets an empty <see cref="ScopedBStr"/> holding a null (<c>0</c>) pointer.
    /// </summary>
    public static ScopedBStr Null => default;

    /// <summary>
    /// Gets the owned unmanaged <c>BSTR</c> pointer, or <c>0</c> when null, detached, or disposed.
    /// </summary>
    public readonly nint Pointer => _pointer;

    /// <summary>
    /// Gets a value indicating whether the current <c>BSTR</c> pointer is null (<c>0</c>).
    /// </summary>
    public readonly bool IsNull => _pointer == 0;

    /// <summary>
    /// Allocates an unmanaged <c>BSTR</c> from <paramref name="value"/> (or returns <see cref="Null"/> when
    /// <paramref name="value"/> is <see langword="null"/>).
    /// </summary>
    /// <param name="value">Optional managed string to allocate as an unmanaged <c>BSTR</c>.</param>
    /// <returns>A <see cref="ScopedBStr"/> owning the allocated <c>BSTR</c>.</returns>
    public static ScopedBStr FromManaged(string? value)
    {
        return value is null ? Null : new ScopedBStr(Marshal.StringToBSTR(value));
    }

    /// <summary>
    /// Takes ownership of an existing unmanaged <c>BSTR</c> pointer (for example one returned by a native export).
    /// </summary>
    /// <param name="bstrPointer">Unmanaged <c>BSTR</c> pointer, or <c>0</c> for <see cref="Null"/>.</param>
    /// <returns>A <see cref="ScopedBStr"/> that will free <paramref name="bstrPointer"/> on disposal.</returns>
    public static ScopedBStr Attach(nint bstrPointer)
    {
        return new ScopedBStr(bstrPointer);
    }

    /// <summary>
    /// Copies the owned <c>BSTR</c> to a managed <see cref="string"/>, or returns <see langword="null"/> when <see cref="IsNull"/> is <see langword="true"/>.
    /// </summary>
    /// <returns>The managed string copy, or <see langword="null"/>.</returns>
    public readonly string? ToManagedString()
    {
        return _pointer == 0 ? null : Marshal.PtrToStringBSTR(_pointer);
    }

    /// <summary>
    /// Releases ownership of the underlying <c>BSTR</c> pointer without freeing it and returns the pointer to the caller.
    /// </summary>
    /// <returns>The detached <c>BSTR</c> pointer, or <c>0</c>.</returns>
    public nint Detach()
    {
        var pointer = _pointer;
        _pointer = 0;
        return pointer;
    }

    /// <summary>
    /// Frees the owned <c>BSTR</c> via <see cref="Marshal.FreeBSTR(IntPtr)"/> if non-null. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        var pointer = _pointer;
        if (pointer == 0)
        {
            return;
        }

        _pointer = 0;
        Marshal.FreeBSTR(pointer);
    }
}
