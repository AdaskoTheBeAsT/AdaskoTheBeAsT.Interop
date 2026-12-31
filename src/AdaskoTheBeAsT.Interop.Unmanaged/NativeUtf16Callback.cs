namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Callback invoked by <see cref="NativeByteString"/> with a pinned NUL-terminated UTF-16 (<c>wchar_t</c>) string pointer
/// and caller-supplied state.
/// </summary>
/// <typeparam name="TState">Caller-supplied state type avoiding closure allocations.</typeparam>
/// <typeparam name="TResult">Return value type.</typeparam>
/// <param name="pointer">
/// Native pointer to the NUL-terminated UTF-16 code-unit sequence, or <c>0</c> when the input was <see langword="null"/>.
/// </param>
/// <param name="charLength">Payload length in UTF-16 code units, excluding the trailing NUL terminator.</param>
/// <param name="state">Caller-supplied state.</param>
/// <returns>Result produced by the callback.</returns>
public delegate TResult NativeUtf16Callback<in TState, out TResult>(
    nint pointer,
    int charLength,
    TState state);
