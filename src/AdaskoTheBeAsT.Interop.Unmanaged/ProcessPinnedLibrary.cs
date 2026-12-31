using System;
using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-safe, single-path, process-lifetime native library slot that loads one canonical module path once,
/// retains its <see cref="UnmanagedLibrary"/> for the process lifetime, and rejects conflicting paths.
/// </summary>
public sealed class ProcessPinnedLibrary
{
    private readonly ProcessPinnedLibrary<UnmanagedLibrary> _inner = new();

    /// <summary>
    /// Gets a value indicating whether a native module has been loaded into this slot.
    /// </summary>
    public bool IsLoaded => _inner.IsLoaded;

    /// <summary>
    /// Gets the canonical full path of the loaded native module, or <see langword="null"/> if not yet loaded.
    /// </summary>
    public string? LoadedPath => _inner.LoadedPath;

    /// <summary>
    /// Gets the process-pinned <see cref="UnmanagedLibrary"/>, or <see langword="null"/> if not yet loaded.
    /// </summary>
    public UnmanagedLibrary? Library => _inner.Library;

    /// <summary>
    /// Loads <paramref name="path"/> on first call, returning the cached <see cref="UnmanagedLibrary"/> on
    /// subsequent calls for the same canonical path and throwing <see cref="InvalidOperationException"/> if a
    /// different path is requested.
    /// </summary>
    /// <param name="path">Path to the native module to load.</param>
    /// <param name="flags">Flags passed to <c>LoadLibraryEx</c> on Windows. Ignored on Linux and macOS.</param>
    /// <returns>The process-pinned <see cref="UnmanagedLibrary"/>.</returns>
    public UnmanagedLibrary GetOrLoad(
        string path,
        LoadLibraryFlags flags = LoadLibraryFlags.LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR
                                 | LoadLibraryFlags.LOAD_LIBRARY_SEARCH_SYSTEM32)
    {
        return _inner.GetOrLoad(path, static library => library, flags);
    }

    /// <summary>
    /// Attempts to retrieve the already-loaded <see cref="UnmanagedLibrary"/> without loading.
    /// </summary>
    /// <param name="library">When this method returns <see langword="true"/>, the loaded library; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if loaded; otherwise <see langword="false"/>.</returns>
    public bool TryGetLibrary([NotNullWhen(true)] out UnmanagedLibrary? library)
    {
        return _inner.TryGetBinding(out library);
    }
}
