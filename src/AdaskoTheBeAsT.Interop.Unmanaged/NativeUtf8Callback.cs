namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Callback invoked with a pinned NUL-terminated UTF-8 native pointer and its non-NUL byte length.
/// </summary>
/// <typeparam name="TState">Caller-supplied state passed without closure allocation.</typeparam>
/// <typeparam name="TResult">Result returned to the caller.</typeparam>
/// <param name="utf8Pointer">Native pointer to NUL-terminated UTF-8 bytes, or <c>0</c> when the input string was <see langword="null"/>.</param>
/// <param name="byteLength">Number of UTF-8 payload bytes excluding the trailing NUL terminator.</param>
/// <param name="state">Caller-supplied state.</param>
/// <returns>The callback result.</returns>
public delegate TResult NativeUtf8Callback<in TState, out TResult>(
    nint utf8Pointer,
    int byteLength,
    TState state);
