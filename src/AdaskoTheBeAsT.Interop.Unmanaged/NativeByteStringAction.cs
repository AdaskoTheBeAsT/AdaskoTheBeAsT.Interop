namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Void callback invoked by <see cref="NativeByteString"/> with a pinned NUL-terminated single-byte string buffer
/// and caller-supplied state.
/// </summary>
/// <typeparam name="TState">Caller-supplied state type avoiding closure allocations.</typeparam>
/// <param name="pointer">
/// Native pointer to the NUL-terminated byte sequence, or <c>0</c> when the input was <see langword="null"/>.
/// </param>
/// <param name="length">Encoded payload byte length, excluding the trailing NUL byte.</param>
/// <param name="state">Caller-supplied state.</param>
public delegate void NativeByteStringAction<in TState>(
    nint pointer,
    int length,
    TState state);
