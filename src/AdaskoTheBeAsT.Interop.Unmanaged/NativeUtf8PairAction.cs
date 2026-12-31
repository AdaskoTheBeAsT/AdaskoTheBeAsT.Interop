namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Void callback invoked by <see cref="NativeUtf8Input"/> with two pinned NUL-terminated UTF-8 input buffers
/// and caller-supplied state.
/// </summary>
/// <typeparam name="TState">Caller-supplied state type avoiding closure allocations.</typeparam>
/// <param name="firstPointer">
/// Native pointer to the first NUL-terminated UTF-8 byte sequence, or <c>0</c> when the first input was <see langword="null"/>.
/// </param>
/// <param name="firstLength">Encoded UTF-8 payload byte length of the first input, excluding its trailing NUL byte.</param>
/// <param name="secondPointer">
/// Native pointer to the second NUL-terminated UTF-8 byte sequence, or <c>0</c> when the second input was <see langword="null"/>.
/// </param>
/// <param name="secondLength">Encoded UTF-8 payload byte length of the second input, excluding its trailing NUL byte.</param>
/// <param name="state">Caller-supplied state.</param>
public delegate void NativeUtf8PairAction<in TState>(
    nint firstPointer,
    int firstLength,
    nint secondPointer,
    int secondLength,
    TState state);
