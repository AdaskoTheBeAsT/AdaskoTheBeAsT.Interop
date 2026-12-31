using System;
#if NET10_0_OR_GREATER
using System.Buffers;
using System.Runtime.CompilerServices;
#endif
using System.Globalization;
using System.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable S6640 // NativeUtf8Input pins and writes stack/unmanaged NUL-terminated UTF-8 byte buffers for C interop.

/// <summary>
/// Provides NUL-terminated UTF-8 input marshaling helpers that reject embedded NUL characters,
/// enforce strict UTF-8 encoding with checked terminator reservation, and use bounded stack storage
/// for small inputs with pooled or owned storage for larger inputs.
/// </summary>
public static class NativeUtf8Input
{
    /// <summary>
    /// Default stack-allocation byte threshold used by scoped helpers before falling back to pooled or heap storage.
    /// </summary>
    public const int DefaultStackBufferByteLimit = 256;

    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Validates that <paramref name="value"/> does not contain embedded NUL (<c>'\0'</c>) characters.
    /// When <paramref name="value"/> is <see langword="null"/>, this method returns without throwing.
    /// </summary>
    /// <param name="value">Optional input string to validate.</param>
    /// <param name="paramName">Optional parameter name reported in <see cref="ArgumentException.ParamName"/>.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> contains a NUL character.</exception>
    public static void ValidateNoEmbeddedNull(
        string? value,
#if NET10_0_OR_GREATER
        [CallerArgumentExpression(nameof(value))]
#endif
        string? paramName = null)
    {
        if (value is null)
        {
            return;
        }

#if NET10_0_OR_GREATER
        if (value.Contains('\0', StringComparison.Ordinal))
#else
        if (value.IndexOf('\0') >= 0)
#endif
        {
            throw new ArgumentException(
                "Input string contains an embedded NUL character, which is invalid for a C NUL-terminated UTF-8 string.",
                paramName ?? nameof(value));
        }
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Validates that <paramref name="value"/> does not contain embedded NUL (<c>'\0'</c>) characters.
    /// </summary>
    /// <param name="value">Input character span to validate.</param>
    /// <param name="paramName">Optional parameter name reported in <see cref="ArgumentException.ParamName"/>.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> contains a NUL character.</exception>
    public static void ValidateNoEmbeddedNull(
        ReadOnlySpan<char> value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value.IndexOf('\0') >= 0)
        {
            throw new ArgumentException(
                "Input string contains an embedded NUL character, which is invalid for a C NUL-terminated UTF-8 string.",
                paramName ?? nameof(value));
        }
    }
#endif

    /// <summary>
    /// Validates <paramref name="value"/> (rejecting embedded NUL characters and invalid UTF-16 surrogates)
    /// and returns the checked UTF-8 byte count including the trailing NUL terminator.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <returns>Encoded UTF-8 payload byte count plus 1 for the NUL terminator.</returns>
    public static int GetNullTerminatedByteCount(string value)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(value);
        return GetNullTerminatedByteCount(value.AsSpan());
#else
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        ValidateNoEmbeddedNull(value, nameof(value));
        var payloadBytes = _strictUtf8.GetByteCount(value);
        return NativeMemoryValidation.CheckedNullTerminatedByteCount(payloadBytes);
#endif
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Validates <paramref name="value"/> (rejecting embedded NUL characters and invalid UTF-16 surrogates)
    /// and returns the checked UTF-8 byte count including the trailing NUL terminator.
    /// </summary>
    /// <param name="value">Input character span without embedded NUL characters.</param>
    /// <returns>Encoded UTF-8 payload byte count plus 1 for the NUL terminator.</returns>
    public static int GetNullTerminatedByteCount(ReadOnlySpan<char> value)
    {
        ValidateNoEmbeddedNull(value);
        var payloadBytes = _strictUtf8.GetByteCount(value);
        return NativeMemoryValidation.CheckedNullTerminatedByteCount(payloadBytes);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/> and explicitly writes
    /// a trailing NUL byte.
    /// </summary>
    /// <param name="value">Input character span without embedded NUL characters.</param>
    /// <param name="destination">Destination span large enough to hold the encoded bytes plus 1 NUL byte.</param>
    /// <returns>The number of non-NUL UTF-8 payload bytes written.</returns>
    public static int WriteNullTerminated(
        ReadOnlySpan<char> value,
        Span<byte> destination)
    {
        var requiredBytes = GetNullTerminatedByteCount(value);
        if (destination.Length < requiredBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                destination.Length,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Destination span length ({0}) is smaller than required NUL-terminated UTF-8 byte count ({1}).",
                    destination.Length,
                    requiredBytes));
        }

        var written = _strictUtf8.GetBytes(value, destination);
        destination[written] = 0;
        return written;
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> as strict UTF-8 into <paramref name="destination"/> at <paramref name="offset"/>
    /// and explicitly writes a trailing NUL byte.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Number of writable bytes starting at <paramref name="offset"/>.</param>
    /// <returns>The number of non-NUL UTF-8 payload bytes written.</returns>
    public static int WriteNullTerminated(
        string value,
        byte[] destination,
        int offset,
        int count)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(destination);
#else
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
#endif

        if (offset < 0 || offset > destination.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Buffer offset is out of range.");
        }

        if (count < 0 || offset > destination.Length - count)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Buffer count exceeds destination length.");
        }

        var requiredBytes = GetNullTerminatedByteCount(value);
        if (count < requiredBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                count,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Destination slice length ({0}) is smaller than required NUL-terminated UTF-8 byte count ({1}).",
                    count,
                    requiredBytes));
        }

        var written = _strictUtf8.GetBytes(value, 0, value.Length, destination, offset);
        destination[offset + written] = 0;
        return written;
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as strict UTF-8 directly into the caller-owned native buffer
    /// <paramref name="destination"/> and explicitly writes a trailing NUL byte.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte pointer large enough for the encoded bytes plus 1 NUL byte.</param>
    /// <param name="destinationLength">Writable capacity of <paramref name="destination"/> in bytes.</param>
    /// <returns>The number of non-NUL UTF-8 payload bytes written.</returns>
    public static unsafe int WriteNullTerminated(
        string value,
        byte* destination,
        int destinationLength)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(value);
#else
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
#endif

        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        var requiredBytes = GetNullTerminatedByteCount(value);
        if (destinationLength < requiredBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destinationLength),
                destinationLength,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Destination buffer length ({0}) is smaller than required NUL-terminated UTF-8 byte count ({1}).",
                    destinationLength,
                    requiredBytes));
        }

        return EncodeIntoPointer(value, destination, destinationLength);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> into <paramref name="stackBuffer"/> when it fits, or rents a buffer
    /// from <see cref="ArrayPool{T}.Shared"/> for larger inputs. Returns rented storage on encoding failures.
    /// </summary>
    /// <param name="value">Optional input string (<see langword="null"/> returns <see cref="NativeUtf8Scope.Null"/>).</param>
    /// <param name="stackBuffer">Caller-owned stack buffer for small inputs.</param>
    /// <returns>A disposable <see cref="NativeUtf8Scope"/> owning any rented array.</returns>
    public static NativeUtf8Scope RentNullTerminated(
        string? value,
        Span<byte> stackBuffer)
    {
        if (value is null)
        {
            return NativeUtf8Scope.Null;
        }

        var requiredBytes = GetNullTerminatedByteCount(value.AsSpan());
        if (requiredBytes <= stackBuffer.Length)
        {
            var written = _strictUtf8.GetBytes(value.AsSpan(), stackBuffer);
            stackBuffer[written] = 0;
            return new NativeUtf8Scope(stackBuffer, written, isNull: false, rented: null);
        }

        var rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            var written = _strictUtf8.GetBytes(value.AsSpan(), rented.AsSpan());
            rented[written] = 0;
            return new NativeUtf8Scope(rented.AsSpan(0, requiredBytes), written, isNull: false, rented: rented);
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(rented);
            throw;
        }
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated UTF-8 buffer (using bounded stack storage for small inputs
    /// and pooled/pinned storage for larger inputs), invokes <paramref name="callback"/> with its pinned pointer,
    /// and deterministically releases any rented buffer even if <paramref name="callback"/> throws.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="value">Optional input string (<see langword="null"/> passes pointer <c>0</c> and length <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving the pinned NUL-terminated UTF-8 pointer and payload byte length.</param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminated<TState, TResult>(
        string? value,
        TState state,
        NativeUtf8Callback<TState, TResult> callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        if (value is null)
        {
            return callback(0, 0, state);
        }

        var requiredBytes = GetNullTerminatedByteCount(value);
        if (requiredBytes <= DefaultStackBufferByteLimit)
        {
            var stackBuf = stackalloc byte[DefaultStackBufferByteLimit];
            var written = EncodeIntoPointer(value, stackBuf, requiredBytes);
            return callback((nint)stackBuf, written, state);
        }

#if NET10_0_OR_GREATER
        var rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            var written = _strictUtf8.GetBytes(value.AsSpan(), rented.AsSpan());
            rented[written] = 0;
            fixed (byte* ptr = rented)
            {
                return callback((nint)ptr, written, state);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
#else
        var buffer = new byte[requiredBytes];
        var writtenBytes = _strictUtf8.GetBytes(value, 0, value.Length, buffer, 0);
        buffer[writtenBytes] = 0;
        fixed (byte* ptr = buffer)
        {
            return callback((nint)ptr, writtenBytes, state);
        }
#endif
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated UTF-8 buffer and invokes <paramref name="callback"/>
    /// with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="value">Optional input string (<see langword="null"/> passes pointer <c>0</c> and length <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving the pinned NUL-terminated UTF-8 pointer and payload byte length.</param>
    public static void InvokeWithNullTerminated<TState>(
        string? value,
        TState state,
        NativeUtf8Action<TState> callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        _ = InvokeWithNullTerminated(
            value,
            (State: state, Callback: callback),
            static (ptr, len, ctx) =>
            {
                ctx.Callback(ptr, len, ctx.State);
                return 0;
            });
    }

    /// <summary>
    /// Encodes <paramref name="first"/> and <paramref name="second"/> as NUL-terminated UTF-8 buffers
    /// (using bounded stack storage for small inputs and pooled/pinned storage for larger inputs), invokes
    /// <paramref name="callback"/> with both pinned pointers, and deterministically releases any rented buffers.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="first">First optional input string (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="second">Second optional input string (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving both pinned NUL-terminated UTF-8 pointers and payload lengths.</param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminated<TState, TResult>(
        string? first,
        string? second,
        TState state,
        NativeUtf8PairCallback<TState, TResult> callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        return InvokeWithNullTerminated(
            first,
            (Second: second, State: state, Callback: callback),
            static (firstPtr, firstLen, outer) => InvokeWithNullTerminated(
                outer.Second,
                (FirstPtr: firstPtr, FirstLen: firstLen, outer.State, outer.Callback),
                static (secondPtr, secondLen, inner) => inner.Callback(
                    inner.FirstPtr,
                    inner.FirstLen,
                    secondPtr,
                    secondLen,
                    inner.State)));
    }

    /// <summary>
    /// Encodes <paramref name="first"/> and <paramref name="second"/> as NUL-terminated UTF-8 buffers
    /// and invokes <paramref name="callback"/> with both pinned pointers.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="first">First optional input string (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="second">Second optional input string (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving both pinned NUL-terminated UTF-8 pointers and payload lengths.</param>
    public static void InvokeWithNullTerminated<TState>(
        string? first,
        string? second,
        TState state,
        NativeUtf8PairAction<TState> callback)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(callback);
#else
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }
#endif

        _ = InvokeWithNullTerminated(
            first,
            second,
            (State: state, Callback: callback),
            static (firstPtr, firstLen, secondPtr, secondLen, ctx) =>
            {
                ctx.Callback(firstPtr, firstLen, secondPtr, secondLen, ctx.State);
                return 0;
            });
    }

    /// <summary>
    /// Allocates an owned unmanaged <see cref="UnmanagedScratchBuffer"/> containing the strict UTF-8 encoding
    /// of <paramref name="value"/> followed by an explicit NUL terminator byte.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <returns>An owned <see cref="UnmanagedScratchBuffer"/> whose <see cref="UnmanagedScratchBuffer.ByteLength"/> equals <c>payloadByteCount + 1</c>.</returns>
    public static unsafe UnmanagedScratchBuffer AllocateNullTerminated(string value)
    {
        var requiredBytes = GetNullTerminatedByteCount(value);
        var buffer = new UnmanagedScratchBuffer(requiredBytes, zeroMemory: false);
        try
        {
            using var lease = buffer.AcquirePointerLease();
            _ = EncodeIntoPointer(value, (byte*)lease.Pointer, requiredBytes);
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    private static unsafe int EncodeIntoPointer(
        string value,
        byte* destination,
        int destinationLength)
    {
        int written;
        if (value.Length == 0)
        {
            written = 0;
        }
        else
        {
            fixed (char* chars = value)
            {
                written = _strictUtf8.GetBytes(chars, value.Length, destination, destinationLength);
            }
        }

        destination[written] = 0;
        return written;
    }
}
