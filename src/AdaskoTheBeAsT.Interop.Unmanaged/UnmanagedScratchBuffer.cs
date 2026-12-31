using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
#if NETFRAMEWORK
using System.Security.Permissions;
#endif

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable SA1121

/// <summary>
/// Reusable unmanaged heap scratch buffer (<see cref="SafeBuffer"/>) with deterministic zero-initialization,
/// bounded <see cref="Clear()"/> helpers, and RAII reference-counted pointer leases (<see cref="AcquirePointerLease"/>).
/// </summary>
#if NETFRAMEWORK
[SecurityPermission(SecurityAction.LinkDemand, UnmanagedCode = true)]
#endif
public sealed class UnmanagedScratchBuffer : SafeBuffer
{
    private static readonly byte[] _zeroChunk = new byte[4096];

    private readonly int _byteLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnmanagedScratchBuffer"/> class.
    /// </summary>
    /// <param name="byteLength">Positive unmanaged buffer byte length to allocate.</param>
    /// <param name="zeroMemory">When <see langword="true"/> (default), zero-fills the allocated unmanaged buffer before returning.</param>
    public UnmanagedScratchBuffer(
        int byteLength,
        bool zeroMemory = true)
        : base(ownsHandle: true)
    {
        if (byteLength <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(byteLength),
                byteLength,
                "Scratch buffer byte length must be greater than zero.");
        }

        _byteLength = byteLength;
        var allocated = Marshal.AllocHGlobal(byteLength);
        SetHandle(allocated);
        Initialize((ulong)byteLength);

        if (zeroMemory)
        {
            try
            {
                ZeroRange(allocated, 0, byteLength);
            }
            catch
            {
                Marshal.FreeHGlobal(allocated);
                SetHandleAsInvalid();
                throw;
            }
        }
    }

    /// <summary>
    /// Gets the size of this unmanaged scratch buffer in bytes.
    /// </summary>
#pragma warning disable RCS1085 // Use auto-implemented property
    public new int ByteLength => _byteLength;
#pragma warning restore RCS1085 // Use auto-implemented property

#if NET10_0_OR_GREATER
    /// <summary>
    /// Allocates an owned <see cref="UnmanagedScratchBuffer"/> and copies <paramref name="data"/> into it.
    /// Disposes the allocation automatically if copying fails.
    /// </summary>
    /// <param name="data">Non-empty source byte span to copy into unmanaged memory.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> initialized with the contents of <paramref name="data"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="data"/> is empty.</exception>
    public static UnmanagedScratchBuffer AllocateCopy(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(data),
                data.Length,
                "Source byte span must be non-empty.");
        }

        var buffer = new UnmanagedScratchBuffer(data.Length, zeroMemory: false);
        try
        {
            using var lease = buffer.AcquirePointerLease();
            data.CopyTo(lease.GetSpan());
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }
#endif

    /// <summary>
    /// Allocates an owned <see cref="UnmanagedScratchBuffer"/> and copies all bytes from <paramref name="data"/> into it.
    /// </summary>
    /// <param name="data">Non-null, non-empty source byte array.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> initialized with the contents of <paramref name="data"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="data"/> is empty.</exception>
    public static UnmanagedScratchBuffer AllocateCopy(byte[] data)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(data);
#else
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
#endif

        return AllocateCopy(data, 0, data.Length);
    }

    /// <summary>
    /// Allocates an owned <see cref="UnmanagedScratchBuffer"/> and copies <paramref name="count"/> bytes
    /// starting at <paramref name="offset"/> from <paramref name="data"/> into it.
    /// </summary>
    /// <param name="data">Non-null source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="data"/>.</param>
    /// <param name="count">Positive number of bytes to copy.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> initialized with the specified slice.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="offset"/> is negative or out of bounds, or <paramref name="count"/> is non-positive or exceeds array bounds.
    /// </exception>
    public static UnmanagedScratchBuffer AllocateCopy(
        byte[] data,
        int offset,
        int count)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(data);
#else
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
#endif

        if (offset < 0 || offset > data.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Buffer offset is out of range.");
        }

        if (count <= 0 || offset > data.Length - count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                count,
                "Buffer count must be positive and within array bounds.");
        }

        var buffer = new UnmanagedScratchBuffer(count, zeroMemory: false);
        try
        {
            using var lease = buffer.AcquirePointerLease();
            Marshal.Copy(data, offset, lease.Pointer, count);
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Zeroes the entire scratch buffer.
    /// </summary>
    public void Clear()
    {
        Clear(0, _byteLength);
    }

    /// <summary>
    /// Zeroes <paramref name="byteCount"/> bytes starting at <paramref name="byteOffset"/> inside this scratch buffer.
    /// </summary>
    /// <param name="byteOffset">Zero-based byte offset inside the buffer.</param>
    /// <param name="byteCount">Non-negative number of bytes to clear.</param>
    public void Clear(
        int byteOffset,
        int byteCount)
    {
        if (byteOffset < 0
            || byteOffset > _byteLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(byteOffset),
                byteOffset,
                "Byte offset is out of buffer bounds.");
        }

        if (byteCount < 0
            || byteOffset > _byteLength - byteCount)
        {
            throw new ArgumentOutOfRangeException(nameof(byteCount), byteCount, "Byte count exceeds buffer bounds.");
        }

        var addedRef = false;
        try
        {
            DangerousAddRef(ref addedRef);
            if (byteCount > 0)
            {
#pragma warning disable S3869
                ZeroRange(DangerousGetHandle(), byteOffset, byteCount);
#pragma warning restore S3869
            }
        }
        finally
        {
            if (addedRef)
            {
                DangerousRelease();
            }
        }
    }

    /// <summary>
    /// Acquires a reference-counted pointer lease keeping this <see cref="UnmanagedScratchBuffer"/> alive across native calls.
    /// </summary>
    /// <returns>A stack-bound <see cref="PointerLease"/> releasing the <see cref="SafeHandle"/> reference on disposal.</returns>
    public PointerLease AcquirePointerLease()
    {
        var addedRef = false;
        DangerousAddRef(ref addedRef);
#pragma warning disable S3869
        var ptr = DangerousGetHandle();
#pragma warning restore S3869
        return new PointerLease(new UnmanagedScratchBufferLeaseState(this, ptr), _byteLength);
    }

    /// <inheritdoc />
    [ExcludeFromCodeCoverage]
    protected override bool ReleaseHandle()
    {
        Marshal.FreeHGlobal(handle);
        return true;
    }

    private static void ZeroRange(
        IntPtr basePointer,
        int byteOffset,
        int byteCount)
    {
        var cursor = byteOffset;
        var end = byteOffset + byteCount;
        while (cursor < end)
        {
            var chunk = Math.Min(_zeroChunk.Length, end - cursor);
            var target = IntPtr.Size == 8
                ? new IntPtr(checked(basePointer.ToInt64() + cursor))
                : new IntPtr(checked(basePointer.ToInt32() + cursor));
            Marshal.Copy(_zeroChunk, 0, target, chunk);
            cursor += chunk;
        }
    }

    /// <summary>
    /// Stack-bound RAII lease holding a reference count on an <see cref="UnmanagedScratchBuffer"/>.
    /// </summary>
    /// <remarks>
    /// Uses a single shared release state so even copied <see cref="PointerLease"/> values release the underlying
    /// <see cref="SafeHandle"/> reference at most once and never expose pointers or spans after disposal.
    /// </remarks>
    [StructLayout(LayoutKind.Auto)]
    public ref struct PointerLease
    {
        private UnmanagedScratchBufferLeaseState? _state;

        internal PointerLease(
            UnmanagedScratchBufferLeaseState state,
            int byteLength)
        {
            _state = state;
            ByteLength = byteLength;
        }

#pragma warning disable IDE0251,MA0102
        /// <summary>
        /// Gets the native pointer to the start of the scratch buffer, or <see cref="IntPtr.Zero"/> once disposed.
        /// </summary>
        public IntPtr Pointer => _state?.Pointer ?? IntPtr.Zero;
#pragma warning restore IDE0251,MA0102

        /// <summary>
        /// Gets the total byte length of the leased scratch buffer.
        /// </summary>
        public int ByteLength { get; }

#if NET10_0_OR_GREATER
        /// <summary>
        /// Returns a writable <see cref="Span{T}"/> over the leased native scratch buffer.
        /// Throws <see cref="ObjectDisposedException"/> if this lease (or any aliased copy) has been disposed.
        /// </summary>
        /// <returns>A span over the leased scratch buffer.</returns>
#pragma warning disable S6640 // PointerLease explicitly projects a validated unmanaged allocation to a stack-bound Span<byte>.
        public readonly unsafe Span<byte> GetSpan()
        {
            var ptr = _state is { IsDisposed: false } state ? state.Pointer : IntPtr.Zero;
            if (ptr == IntPtr.Zero)
            {
                throw new ObjectDisposedException(nameof(PointerLease));
            }

            return new Span<byte>((void*)ptr, ByteLength);
        }
#pragma warning restore S6640
#endif

        /// <summary>
        /// Releases the <see cref="SafeHandle"/> reference acquired by <see cref="AcquirePointerLease"/>.
        /// Idempotent on repeated calls and across copied struct instances.
        /// </summary>
        public void Dispose()
        {
            var state = _state;
            if (state is null)
            {
                return;
            }

            _state = null;
            state.Release();
        }
    }
}
