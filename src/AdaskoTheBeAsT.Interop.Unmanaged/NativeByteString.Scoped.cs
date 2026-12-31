using System;
#if NET10_0_OR_GREATER
using System.Buffers;
#endif

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable S6640 // Scoped byte-string helpers pin stack/pooled buffers and strings to expose raw pointers for native C ABI calls.
#pragma warning disable CC0031 // Delegate null checks are enforced upfront by ValidateCallbackNotNull.
public static partial class NativeByteString
{
    /// <summary>
    /// Default stack-allocation byte threshold used by scoped single-byte helpers before falling back to pooled or heap storage.
    /// </summary>
    public const int DefaultStackBufferByteLimit = 256;

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated 7-bit ASCII buffer (using bounded stack storage for small inputs
    /// and pooled/pinned storage for larger inputs) and invokes <paramref name="callback"/> with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="value">Optional 7-bit ASCII string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving the pinned NUL-terminated ASCII pointer and payload byte length.</param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminatedAscii<TState, TResult>(
        string? value,
        TState state,
        NativeByteStringCallback<TState, TResult> callback)
    {
        return InvokeWithNullTerminatedSingleByte(value, maxCharValue: 0x7F, state, callback);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated 7-bit ASCII buffer and invokes <paramref name="callback"/>
    /// with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="value">Optional 7-bit ASCII string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving the pinned NUL-terminated ASCII pointer and payload byte length.</param>
    public static void InvokeWithNullTerminatedAscii<TState>(
        string? value,
        TState state,
        NativeByteStringAction<TState> callback)
    {
        ValidateCallbackNotNull(callback, nameof(callback));
        _ = InvokeWithNullTerminatedAscii(
            value,
            (State: state, Callback: callback),
            static (ptr, len, ctx) =>
            {
                ctx.Callback(ptr, len, ctx.State);
                return 0;
            });
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated ISO-8859-1 (Latin-1) buffer (using bounded stack storage for small inputs
    /// and pooled/pinned storage for larger inputs) and invokes <paramref name="callback"/> with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="value">Optional Latin-1 string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving the pinned NUL-terminated Latin-1 pointer and payload byte length.</param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminatedLatin1<TState, TResult>(
        string? value,
        TState state,
        NativeByteStringCallback<TState, TResult> callback)
    {
        return InvokeWithNullTerminatedSingleByte(value, maxCharValue: 0xFF, state, callback);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated ISO-8859-1 (Latin-1) buffer and invokes <paramref name="callback"/>
    /// with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="value">Optional Latin-1 string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving the pinned NUL-terminated Latin-1 pointer and payload byte length.</param>
    public static void InvokeWithNullTerminatedLatin1<TState>(
        string? value,
        TState state,
        NativeByteStringAction<TState> callback)
    {
        ValidateCallbackNotNull(callback, nameof(callback));
        _ = InvokeWithNullTerminatedLatin1(
            value,
            (State: state, Callback: callback),
            static (ptr, len, ctx) =>
            {
                ctx.Callback(ptr, len, ctx.State);
                return 0;
            });
    }

    /// <summary>
    /// Validates <paramref name="value"/> for embedded NUL characters, pins its managed UTF-16 buffer in place
    /// (zero allocation and zero copy), and invokes <paramref name="callback"/> with its NUL-terminated pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="value">Optional UTF-16 string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving the pinned NUL-terminated UTF-16 pointer and character length.</param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminatedUtf16<TState, TResult>(
        string? value,
        TState state,
        NativeUtf16Callback<TState, TResult> callback)
    {
        ValidateCallbackNotNull(callback, nameof(callback));

        if (value is null)
        {
            return callback(0, 0, state);
        }

        ValidateNoEmbeddedNull(value);
        fixed (char* ptr = value)
        {
            return callback((nint)ptr, value.Length, state);
        }
    }

    /// <summary>
    /// Validates <paramref name="value"/> for embedded NUL characters, pins its managed UTF-16 buffer in place,
    /// and invokes <paramref name="callback"/> with its NUL-terminated pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="value">Optional UTF-16 string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving the pinned NUL-terminated UTF-16 pointer and character length.</param>
    public static void InvokeWithNullTerminatedUtf16<TState>(
        string? value,
        TState state,
        NativeUtf16Action<TState> callback)
    {
        ValidateCallbackNotNull(callback, nameof(callback));
        _ = InvokeWithNullTerminatedUtf16(
            value,
            (State: state, Callback: callback),
            static (ptr, len, ctx) =>
            {
                ctx.Callback(ptr, len, ctx.State);
                return 0;
            });
    }

    private static unsafe TResult InvokeWithNullTerminatedSingleByte<TState, TResult>(
        string? value,
        int maxCharValue,
        TState state,
        NativeByteStringCallback<TState, TResult> callback)
    {
        ValidateCallbackNotNull(callback, nameof(callback));

        if (value is null)
        {
            return callback(0, 0, state);
        }

        if (maxCharValue == 0x7F)
        {
            ValidateAsciiCharactersNoEmbeddedNull(value);
        }
        else
        {
            ValidateLatin1CharactersNoEmbeddedNull(value);
        }

        var requiredBytes = NativeMemoryValidation.CheckedNullTerminatedByteCount(value.Length);
        if (requiredBytes <= DefaultStackBufferByteLimit)
        {
            var stackBuf = stackalloc byte[DefaultStackBufferByteLimit];
            EncodeSingleByteIntoPointer(value, stackBuf);
            return callback((nint)stackBuf, value.Length, state);
        }

#if NET10_0_OR_GREATER
        var rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            fixed (byte* ptr = rented)
            {
                EncodeSingleByteIntoPointer(value, ptr);
                return callback((nint)ptr, value.Length, state);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
#else
        var buffer = new byte[requiredBytes];
        fixed (byte* ptr = buffer)
        {
            EncodeSingleByteIntoPointer(value, ptr);
            return callback((nint)ptr, value.Length, state);
        }
#endif
    }

    private static unsafe void EncodeSingleByteIntoPointer(
        string value,
        byte* destination)
    {
        for (var i = 0; i < value.Length; i++)
        {
            destination[i] = (byte)value[i];
        }

        destination[value.Length] = 0;
    }

    private static void ValidateCallbackNotNull(
        object? callback,
        string paramName)
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentNullException.ThrowIfNull(callback, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (callback is null)
        {
            throw new ArgumentNullException(paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }
}
#pragma warning restore CC0031
#pragma warning restore S6640
