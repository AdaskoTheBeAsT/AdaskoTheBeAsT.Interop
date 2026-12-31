#if NET10_0_OR_GREATER
using System;
using System.Buffers;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Stack-bound scope owning either a caller-provided stack buffer or a rented <see cref="ArrayPool{T}"/> buffer
/// containing a NUL-terminated system ANSI (<c>CP_ACP</c> on Windows, UTF-8 on non-Windows) byte sequence.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public ref struct NativeAnsiScope
{
    private readonly ReadOnlySpan<byte> _buffer;
    private readonly bool _hasValue;
    private byte[]? _rented;

    internal NativeAnsiScope(
        ReadOnlySpan<byte> buffer,
        int payloadLength,
        bool isNull,
        byte[]? rented)
    {
        _buffer = buffer;
        PayloadLength = payloadLength;
        _hasValue = !isNull;
        _rented = rented;
    }

    /// <summary>
    /// Gets a null scope representing a <see langword="null"/> input string.
    /// </summary>
    public static NativeAnsiScope Null => default;

    /// <summary>
    /// Gets a value indicating whether the original input was <see langword="null"/>.
    /// </summary>
    public readonly bool IsNull => !_hasValue;

    /// <summary>
    /// Gets the encoded ANSI payload length in bytes, excluding the trailing NUL terminator.
    /// </summary>
    public int PayloadLength { get; }

    /// <summary>
    /// Gets a value indicating whether this scope backed its storage from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    public readonly bool IsPooled => _rented is not null;

    /// <summary>
    /// Gets the NUL-terminated ANSI byte span (empty only when <see cref="IsNull"/> is <see langword="true"/>).
    /// </summary>
    public readonly ReadOnlySpan<byte> NullTerminatedBytes => !_hasValue
        ? ReadOnlySpan<byte>.Empty
        : _buffer.Slice(0, PayloadLength + 1);

    /// <summary>
    /// Gets the ANSI payload bytes excluding the trailing NUL terminator.
    /// </summary>
    public readonly ReadOnlySpan<byte> PayloadBytes => !_hasValue
        ? ReadOnlySpan<byte>.Empty
        : _buffer.Slice(0, PayloadLength);

    /// <summary>
    /// Returns any pooled backing array to <see cref="ArrayPool{T}.Shared"/>. Idempotent on repeated calls.
    /// </summary>
    public void Dispose()
    {
        var rented = _rented;
        if (rented is null)
        {
            return;
        }

        _rented = null;
        ArrayPool<byte>.Shared.Return(rented);
    }
}
#endif
