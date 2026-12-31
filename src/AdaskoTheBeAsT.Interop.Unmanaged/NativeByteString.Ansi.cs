using System;
#if NET10_0_OR_GREATER
using System.Buffers;
#endif
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable S6640 // Windows CP_ACP ANSI marshaling calls Win32 WideCharToMultiByte/MultiByteToWideChar over pinned managed/stack buffers.
#pragma warning disable CC0031 // Delegate null checks are enforced upfront by ValidateCallbackNotNull.
public static partial class NativeByteString
{
    /// <summary>
    /// Computes the NUL-terminated system ANSI byte count (<c>CP_ACP</c> on Windows; strict UTF-8 on non-Windows)
    /// for <paramref name="value"/>, rejecting embedded NUL characters and (when <paramref name="strict"/> is
    /// <see langword="true"/>) unmappable or best-fit characters.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), rejects best-fit substitutions and unmappable characters with
    /// <see cref="EncoderFallbackException"/>. When <see langword="false"/>, permits system default fallback mapping.
    /// </param>
    /// <returns>Encoded ANSI payload byte count plus 1 for the trailing NUL byte.</returns>
    public static int GetNullTerminatedAnsiByteCount(
        string value,
        bool strict = true)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateNoEmbeddedNull(value);
        var payloadBytes = MeasureAnsiByteCount(value, strict);
        return NativeMemoryValidation.CheckedNullTerminatedByteCount(payloadBytes);
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Computes the NUL-terminated system ANSI byte count (<c>CP_ACP</c> on Windows; strict UTF-8 on non-Windows)
    /// for <paramref name="value"/>, rejecting embedded NUL characters and (when <paramref name="strict"/> is
    /// <see langword="true"/>) unmappable or best-fit characters.
    /// </summary>
    /// <param name="value">Input character span without embedded NUL characters.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), rejects best-fit substitutions and unmappable characters with
    /// <see cref="EncoderFallbackException"/>.
    /// </param>
    /// <returns>Encoded ANSI payload byte count plus 1 for the trailing NUL byte.</returns>
    public static int GetNullTerminatedAnsiByteCount(
        ReadOnlySpan<char> value,
        bool strict = true)
    {
        ValidateNoEmbeddedNull(value);
        var payloadBytes = MeasureAnsiByteCount(value, strict);
        return NativeMemoryValidation.CheckedNullTerminatedByteCount(payloadBytes);
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> using the system ANSI code page (<c>CP_ACP</c> on Windows; UTF-8 on non-Windows)
    /// into <paramref name="destination"/>, writes a trailing NUL byte, and zeroes all remaining bytes in
    /// <c>destination[offset .. offset + count)</c>.
    /// </summary>
    /// <param name="value">Input string without embedded NUL characters.</param>
    /// <param name="destination">Destination byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="destination"/>.</param>
    /// <param name="count">Fixed buffer byte length (must be at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates cleanly on character/surrogate boundaries to fit <c>count - 1</c> bytes.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), throws <see cref="EncoderFallbackException"/> if any character cannot be
    /// represented cleanly in the active system ANSI code page without best-fit substitution.
    /// </param>
    /// <returns>The number of non-NUL ANSI payload bytes written.</returns>
    public static unsafe int WriteNullTerminatedAnsi(
        string value,
        byte[] destination,
        int offset,
        int count,
        bool truncate = false,
        bool strict = true)
    {
        ValidateStringNotNull(value, nameof(value));
        ValidateBufferSlice(destination, offset, count, nameof(destination), nameof(count));
        ValidateMinNullTerminatedCount(count, nameof(count));
        ValidateNoEmbeddedNull(value);

        var maxPayload = count - 1;
        var requiredPayload = MeasureAnsiByteCount(value, strict);
        var charCount = value.Length;
        if (requiredPayload > maxPayload)
        {
            if (!truncate)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    requiredPayload,
                    $"ANSI encoded length ({requiredPayload.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated buffer capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
            }

            charCount = FindFittingAnsiCharCount(value, maxPayload, strict);
        }

        var written = 0;
        if (charCount > 0)
        {
            fixed (char* src = value)
            {
                fixed (byte* dst = &destination[offset])
                {
                    written = EncodeAnsiCharsToPointer(src, charCount, dst, maxPayload, strict);
                }
            }
        }

        Array.Clear(destination, offset + written, count - written);
        return written;
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Encodes <paramref name="value"/> using the system ANSI code page (<c>CP_ACP</c> on Windows; UTF-8 on non-Windows)
    /// into <paramref name="destination"/>, writes a trailing NUL byte, and zeroes all remaining bytes in <paramref name="destination"/>.
    /// </summary>
    /// <param name="value">Input character span without embedded NUL characters.</param>
    /// <param name="destination">Fixed destination byte span (must have length at least 1).</param>
    /// <param name="truncate">When <see langword="true"/>, truncates cleanly on character/surrogate boundaries to fit <c>destination.Length - 1</c> bytes.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), throws <see cref="EncoderFallbackException"/> if any character cannot be
    /// represented cleanly in the active system ANSI code page without best-fit substitution.
    /// </param>
    /// <returns>The number of non-NUL ANSI payload bytes written.</returns>
    public static unsafe int WriteNullTerminatedAnsi(
        ReadOnlySpan<char> value,
        Span<byte> destination,
        bool truncate = false,
        bool strict = true)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destination),
                0,
                "Null-terminated destination span must have length >= 1.");
        }

        ValidateNoEmbeddedNull(value);

        var maxPayload = destination.Length - 1;
        var requiredPayload = MeasureAnsiByteCount(value, strict);
        var charCount = value.Length;
        if (requiredPayload > maxPayload)
        {
            if (!truncate)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    requiredPayload,
                    $"ANSI encoded length ({requiredPayload.ToString(CultureInfo.InvariantCulture)}) exceeds null-terminated destination capacity ({maxPayload.ToString(CultureInfo.InvariantCulture)} bytes).");
            }

            charCount = FindFittingAnsiCharCount(value, maxPayload, strict);
        }

        var written = 0;
        if (charCount > 0)
        {
            fixed (char* src = value)
            {
                fixed (byte* dst = destination)
                {
                    written = EncodeAnsiCharsToPointer(src, charCount, dst, maxPayload, strict);
                }
            }
        }

        destination.Slice(written).Clear();
        return written;
    }
#endif

    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) system ANSI string (<c>CP_ACP</c> on Windows;
    /// UTF-8 on non-Windows) from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte array.</param>
    /// <param name="offset">Zero-based start offset in <paramref name="source"/>.</param>
    /// <param name="count">Maximum number of bytes to inspect.</param>
    /// <returns>The decoded managed string.</returns>
    public static unsafe string ReadNullTerminatedAnsi(
        byte[] source,
        int offset,
        int count)
    {
        ValidateBufferSlice(source, offset, count, nameof(source), nameof(count));
        var length = 0;
        while (length < count
               && source[offset + length] != 0)
        {
            length++;
        }

        if (length == 0)
        {
            return string.Empty;
        }

        fixed (byte* ptr = &source[offset])
        {
            return DecodeAnsiPointer(ptr, length);
        }
    }

#if NET10_0_OR_GREATER
    /// <summary>
    /// Decodes a NUL-terminated (or fixed-width when no NUL byte is present) system ANSI string (<c>CP_ACP</c> on Windows;
    /// UTF-8 on non-Windows) from <paramref name="source"/>.
    /// </summary>
    /// <param name="source">Source byte span.</param>
    /// <returns>The decoded managed string.</returns>
    public static unsafe string ReadNullTerminatedAnsi(ReadOnlySpan<byte> source)
    {
        var nulIndex = source.IndexOf((byte)0);
        var slice = nulIndex >= 0 ? source.Slice(0, nulIndex) : source;
        if (slice.IsEmpty)
        {
            return string.Empty;
        }

        fixed (byte* ptr = slice)
        {
            return DecodeAnsiPointer(ptr, slice.Length);
        }
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated system ANSI byte sequence (<c>CP_ACP</c> on Windows;
    /// UTF-8 on non-Windows) into <paramref name="stackBuffer"/> when it fits, or rents a buffer from
    /// <see cref="ArrayPool{T}.Shared"/> for larger inputs.
    /// </summary>
    /// <param name="value">Optional input string (<see langword="null"/> returns <see cref="NativeAnsiScope.Null"/>).</param>
    /// <param name="stackBuffer">Caller-owned stack buffer for small inputs.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), rejects unmappable or best-fit characters with <see cref="EncoderFallbackException"/>.
    /// </param>
    /// <returns>A disposable <see cref="NativeAnsiScope"/> owning any rented array.</returns>
    public static unsafe NativeAnsiScope RentNullTerminatedAnsi(
        string? value,
        Span<byte> stackBuffer,
        bool strict = true)
    {
        if (value is null)
        {
            return NativeAnsiScope.Null;
        }

        var requiredBytes = GetNullTerminatedAnsiByteCount(value.AsSpan(), strict);
        var payloadBytes = requiredBytes - 1;
        if (requiredBytes <= stackBuffer.Length)
        {
            var written = EncodeAnsiStringToSpan(value, stackBuffer, payloadBytes, strict);
            stackBuffer[written] = 0;
            return new NativeAnsiScope(stackBuffer, written, isNull: false, rented: null);
        }

        var rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            var written = EncodeAnsiStringToSpan(value, rented.AsSpan(0, requiredBytes), payloadBytes, strict);
            rented[written] = 0;
            return new NativeAnsiScope(rented.AsSpan(0, requiredBytes), written, isNull: false, rented: rented);
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(rented);
            throw;
        }
    }
#endif

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated system ANSI buffer (<c>CP_ACP</c> on Windows; UTF-8 on non-Windows)
    /// using bounded stack storage for small inputs and pooled/pinned storage for larger inputs, and invokes
    /// <paramref name="callback"/> with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <typeparam name="TResult">Return value type.</typeparam>
    /// <param name="value">Optional input string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Callback receiving the pinned NUL-terminated ANSI pointer and payload byte length.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), throws <see cref="EncoderFallbackException"/> if any character cannot be
    /// encoded cleanly without best-fit substitution.
    /// </param>
    /// <returns>The value returned by <paramref name="callback"/>.</returns>
    public static unsafe TResult InvokeWithNullTerminatedAnsi<TState, TResult>(
        string? value,
        TState state,
        NativeByteStringCallback<TState, TResult> callback,
        bool strict = true)
    {
        ValidateCallbackNotNull(callback, nameof(callback));

        if (value is null)
        {
            return callback(0, 0, state);
        }

        var requiredBytes = GetNullTerminatedAnsiByteCount(value, strict);
        var payloadBytes = requiredBytes - 1;
        if (requiredBytes <= DefaultStackBufferByteLimit)
        {
            var stackBuf = stackalloc byte[DefaultStackBufferByteLimit];
            var written = EncodeNullTerminatedAnsiToPointer(value, stackBuf, payloadBytes, strict);
            return callback((nint)stackBuf, written, state);
        }

        return InvokeWithPooledNullTerminatedAnsi(value, requiredBytes, payloadBytes, strict, state, callback);
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as a NUL-terminated system ANSI buffer (<c>CP_ACP</c> on Windows; UTF-8 on non-Windows)
    /// and invokes <paramref name="callback"/> with its pinned native pointer.
    /// </summary>
    /// <typeparam name="TState">Caller state type.</typeparam>
    /// <param name="value">Optional input string without embedded NUL characters (<see langword="null"/> passes pointer <c>0</c>).</param>
    /// <param name="state">Caller state passed to <paramref name="callback"/>.</param>
    /// <param name="callback">Void callback receiving the pinned NUL-terminated ANSI pointer and payload byte length.</param>
    /// <param name="strict">
    /// When <see langword="true"/> (default), throws <see cref="EncoderFallbackException"/> if any character cannot be
    /// encoded cleanly without best-fit substitution.
    /// </param>
    public static void InvokeWithNullTerminatedAnsi<TState>(
        string? value,
        TState state,
        NativeByteStringAction<TState> callback,
        bool strict = true)
    {
        ValidateCallbackNotNull(callback, nameof(callback));
        _ = InvokeWithNullTerminatedAnsi(
            value,
            (State: state, Callback: callback),
            static (ptr, len, ctx) =>
            {
                ctx.Callback(ptr, len, ctx.State);
                return 0;
            },
            strict);
    }

    internal static unsafe int MeasureAnsiCharsByteCount(
        char* chars,
        int charCount,
        bool strict)
    {
        if (charCount == 0)
        {
            return 0;
        }

        if (!UseWindowsAcp())
        {
            var encoding = strict ? _strictUtf8 : Encoding.UTF8;
            return encoding.GetByteCount(chars, charCount);
        }

        return MeasureWindowsAcpByteCount(chars, charCount, strict);
    }

    internal static unsafe int EncodeAnsiCharsToPointer(
        char* chars,
        int charCount,
        byte* destination,
        int destinationLength,
        bool strict)
    {
        if (charCount == 0)
        {
            return 0;
        }

        if (!UseWindowsAcp())
        {
            var encoding = strict ? _strictUtf8 : Encoding.UTF8;
            return encoding.GetBytes(chars, charCount, destination, destinationLength);
        }

        return EncodeWindowsAcpToPointer(chars, charCount, destination, destinationLength, strict);
    }

    internal static unsafe string DecodeAnsiPointer(
        byte* source,
        int byteCount)
    {
        if (byteCount == 0)
        {
            return string.Empty;
        }

        if (!UseWindowsAcp())
        {
            return Encoding.UTF8.GetString(source, byteCount);
        }

        var charCount = WindowsNativeMethods.MultiByteToWideChar(
            WindowsNativeMethods.CodePageAcp,
            dwFlags: 0,
            source,
            byteCount,
            lpWideCharStr: null,
            cchWideChar: 0);
        if (charCount <= 0)
        {
            ThrowWin32AnsiError("MultiByteToWideChar");
        }

        if (charCount <= DefaultStackBufferByteLimit)
        {
            var stackChars = stackalloc char[charCount];
            var written = DecodeWindowsAcpToChars(source, byteCount, stackChars, charCount);
            return new string(stackChars, 0, written);
        }

        return DecodeLargeWindowsAcp(source, byteCount, charCount);
    }

    private static bool UseWindowsAcp()
    {
        return NativeLoader.IsWindows()
               && WindowsNativeMethods.GetACP() != WindowsNativeMethods.CodePageUtf8;
    }

#if NET10_0_OR_GREATER
    private static unsafe int EncodeAnsiStringToSpan(
        string value,
        Span<byte> destination,
        int payloadBytes,
        bool strict)
    {
        if (value.Length == 0)
        {
            return 0;
        }

        fixed (char* src = value)
        {
            fixed (byte* dst = destination)
            {
                return EncodeAnsiCharsToPointer(src, value.Length, dst, payloadBytes, strict);
            }
        }
    }
#endif

    private static unsafe int EncodeNullTerminatedAnsiToPointer(
        string value,
        byte* destination,
        int payloadBytes,
        bool strict)
    {
        var written = 0;
        if (value.Length > 0)
        {
            fixed (char* src = value)
            {
                written = EncodeAnsiCharsToPointer(src, value.Length, destination, payloadBytes, strict);
            }
        }

        destination[written] = 0;
        return written;
    }

    private static unsafe TResult InvokeWithPooledNullTerminatedAnsi<TState, TResult>(
        string value,
        int requiredBytes,
        int payloadBytes,
        bool strict,
        TState state,
        NativeByteStringCallback<TState, TResult> callback)
    {
#if NET10_0_OR_GREATER
        var rented = ArrayPool<byte>.Shared.Rent(requiredBytes);
        try
        {
            fixed (byte* dst = rented)
            {
                var written = EncodeNullTerminatedAnsiToPointer(value, dst, payloadBytes, strict);
                return callback((nint)dst, written, state);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
#else
        var buffer = new byte[requiredBytes];
        fixed (byte* dst = buffer)
        {
            var written = EncodeNullTerminatedAnsiToPointer(value, dst, payloadBytes, strict);
            return callback((nint)dst, written, state);
        }
#endif
    }

    private static unsafe int DecodeWindowsAcpToChars(
        byte* source,
        int byteCount,
        char* destination,
        int charCapacity)
    {
        var written = WindowsNativeMethods.MultiByteToWideChar(
            WindowsNativeMethods.CodePageAcp,
            dwFlags: 0,
            source,
            byteCount,
            destination,
            charCapacity);
        if (written <= 0)
        {
            ThrowWin32AnsiError("MultiByteToWideChar");
        }

        return written;
    }

    private static unsafe string DecodeLargeWindowsAcp(
        byte* source,
        int byteCount,
        int charCount)
    {
#if NET10_0_OR_GREATER
        return string.Create(
            charCount,
            (Source: (nint)source, ByteCount: byteCount),
            static (span, state) =>
            {
                fixed (char* dst = span)
                {
                    _ = DecodeWindowsAcpToChars((byte*)state.Source, state.ByteCount, dst, span.Length);
                }
            });
#else
        var buffer = new char[charCount];
        fixed (char* dst = buffer)
        {
            var written = DecodeWindowsAcpToChars(source, byteCount, dst, charCount);
            return new string(buffer, 0, written);
        }
#endif
    }

    private static unsafe int MeasureAnsiByteCount(
        string value,
        bool strict)
    {
        if (value.Length == 0)
        {
            return 0;
        }

        fixed (char* chars = value)
        {
            return MeasureAnsiCharsByteCount(chars, value.Length, strict);
        }
    }

#if NET10_0_OR_GREATER
    private static unsafe int MeasureAnsiByteCount(
        ReadOnlySpan<char> value,
        bool strict)
    {
        if (value.IsEmpty)
        {
            return 0;
        }

        fixed (char* chars = value)
        {
            return MeasureAnsiCharsByteCount(chars, value.Length, strict);
        }
    }
#endif

    private static unsafe int MeasureWindowsAcpByteCount(
        char* chars,
        int charCount,
        bool strict)
    {
        var usedDefaultChar = 0;
        var flags = strict ? WindowsNativeMethods.WideCharNoBestFitChars : 0U;
        var byteCount = WindowsNativeMethods.WideCharToMultiByte(
            WindowsNativeMethods.CodePageAcp,
            flags,
            chars,
            charCount,
            lpMultiByteStr: null,
            cbMultiByte: 0,
            lpDefaultChar: null,
            strict ? &usedDefaultChar : null);

        if (byteCount == 0 && Marshal.GetLastWin32Error() == WindowsNativeMethods.ErrorInvalidFlags)
        {
            usedDefaultChar = 0;
            byteCount = WindowsNativeMethods.WideCharToMultiByte(
                WindowsNativeMethods.CodePageAcp,
                dwFlags: 0,
                chars,
                charCount,
                lpMultiByteStr: null,
                cbMultiByte: 0,
                lpDefaultChar: null,
                lpUsedDefaultChar: null);
        }

        if (byteCount <= 0)
        {
            ThrowWin32AnsiError("WideCharToMultiByte");
        }

        if (strict && usedDefaultChar != 0)
        {
            throw new EncoderFallbackException(
                "String contains characters that cannot be represented in the active Windows ANSI code page (CP_ACP) without lossy fallback.");
        }

        return byteCount;
    }

    private static unsafe int EncodeWindowsAcpToPointer(
        char* chars,
        int charCount,
        byte* destination,
        int destinationLength,
        bool strict)
    {
        var usedDefaultChar = 0;
        var flags = strict ? WindowsNativeMethods.WideCharNoBestFitChars : 0U;
        var written = WindowsNativeMethods.WideCharToMultiByte(
            WindowsNativeMethods.CodePageAcp,
            flags,
            chars,
            charCount,
            destination,
            destinationLength,
            lpDefaultChar: null,
            strict ? &usedDefaultChar : null);

        if (written == 0 && Marshal.GetLastWin32Error() == WindowsNativeMethods.ErrorInvalidFlags)
        {
            usedDefaultChar = 0;
            written = WindowsNativeMethods.WideCharToMultiByte(
                WindowsNativeMethods.CodePageAcp,
                dwFlags: 0,
                chars,
                charCount,
                destination,
                destinationLength,
                lpDefaultChar: null,
                lpUsedDefaultChar: null);
        }

        if (written <= 0)
        {
            ThrowWin32AnsiError("WideCharToMultiByte");
        }

        if (strict && usedDefaultChar != 0)
        {
            throw new EncoderFallbackException(
                "String contains characters that cannot be represented in the active Windows ANSI code page (CP_ACP) without lossy fallback.");
        }

        return written;
    }

    private static unsafe int FindFittingAnsiCharCount(
        string value,
        int maxPayloadBytes,
        bool strict)
    {
        if (maxPayloadBytes <= 0 || value.Length == 0)
        {
            return 0;
        }

        fixed (char* chars = value)
        {
            return FindFittingAnsiCharCount(chars, value.Length, maxPayloadBytes, strict);
        }
    }

#if NET10_0_OR_GREATER
    private static unsafe int FindFittingAnsiCharCount(
        ReadOnlySpan<char> value,
        int maxPayloadBytes,
        bool strict)
    {
        if (maxPayloadBytes <= 0 || value.IsEmpty)
        {
            return 0;
        }

        fixed (char* chars = value)
        {
            return FindFittingAnsiCharCount(chars, value.Length, maxPayloadBytes, strict);
        }
    }
#endif

    private static unsafe int FindFittingAnsiCharCount(
        char* chars,
        int totalChars,
        int maxPayloadBytes,
        bool strict)
    {
        var low = 0;
        var high = totalChars;
        while (low < high)
        {
            var mid = low + ((high - low + 1) / 2);
            var candidate = mid;
            if (candidate < totalChars && char.IsHighSurrogate(chars[candidate - 1]))
            {
                candidate--;
            }

            if (candidate <= low)
            {
                var next = mid + 1;
                if (next <= high && MeasureAnsiCharsByteCount(chars, next, strict) <= maxPayloadBytes)
                {
                    low = next;
                }
                else
                {
                    break;
                }

                continue;
            }

            if (MeasureAnsiCharsByteCount(chars, candidate, strict) <= maxPayloadBytes)
            {
                low = candidate;
            }
            else
            {
                high = candidate - 1;
            }
        }

        return low;
    }

    private static void ThrowWin32AnsiError(string apiName)
    {
        var error = Marshal.GetLastWin32Error();
        throw new Win32Exception(
            error,
            $"{apiName} failed with Win32 error {error.ToString(CultureInfo.InvariantCulture)}.");
    }
}
#pragma warning restore CC0031
#pragma warning restore S6640
