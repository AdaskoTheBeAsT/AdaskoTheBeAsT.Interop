using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Thread-safe, single-path, process-lifetime native library binding that loads and binds one canonical module
/// path once, retains its <see cref="UnmanagedLibrary"/> for the process lifetime, and rejects conflicting paths.
/// </summary>
/// <typeparam name="TBinding">Reference type holding the bound native API or exports.</typeparam>
public sealed class ProcessPinnedLibrary<TBinding>
    where TBinding : class
{
#if NET10_0_OR_GREATER
    private readonly Lock _syncRoot = new();
#else
    private readonly object _syncRoot = new();
#endif

    // Intentionally retained for the entire process lifetime; never disposed once loaded.
    private UnmanagedLibrary? _library;
    private TBinding? _binding;
    private string? _loadedPath;

    /// <summary>
    /// Gets a value indicating whether a native module has been bound to this slot.
    /// </summary>
    public bool IsLoaded
    {
        get
        {
            lock (_syncRoot)
            {
                return _binding is not null;
            }
        }
    }

    /// <summary>
    /// Gets the canonical full path of the bound native module, or <see langword="null"/> if not yet loaded.
    /// </summary>
    public string? LoadedPath
    {
        get
        {
            lock (_syncRoot)
            {
                return _loadedPath;
            }
        }
    }

    /// <summary>
    /// Gets the process-pinned <see cref="UnmanagedLibrary"/>, or <see langword="null"/> if not yet loaded.
    /// </summary>
    public UnmanagedLibrary? Library
    {
        get
        {
            lock (_syncRoot)
            {
                return _library;
            }
        }
    }

    /// <summary>
    /// Gets the bound <typeparamref name="TBinding"/> instance, or <see langword="null"/> if not yet loaded.
    /// </summary>
    public TBinding? Binding
    {
        get
        {
            lock (_syncRoot)
            {
                return _binding;
            }
        }
    }

    /// <summary>
    /// Loads and binds <paramref name="path"/> on first call, returning the cached <typeparamref name="TBinding"/>
    /// on subsequent calls for the same canonical path and throwing <see cref="InvalidOperationException"/> if a
    /// different path is requested.
    /// </summary>
    /// <param name="path">Path to the native module to load (canonicalized via <see cref="Path.GetFullPath(string)"/>).</param>
    /// <param name="binder">Delegate binding the loaded <see cref="UnmanagedLibrary"/> into a <typeparamref name="TBinding"/>.</param>
    /// <param name="flags">Flags passed to <c>LoadLibraryEx</c> on Windows. Ignored on Linux and macOS.</param>
    /// <returns>The process-pinned <typeparamref name="TBinding"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null, empty, whitespace-only, or contains NUL.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="binder"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a different native module path is already bound, or when <paramref name="binder"/> returns <see langword="null"/>.
    /// </exception>
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The loaded UnmanagedLibrary is intentionally retained for the process lifetime once binding succeeds, and disposed by UnmanagedLibrary.LoadAndBind if binding fails.")]
    public TBinding GetOrLoad(
        string path,
        Func<UnmanagedLibrary, TBinding> binder,
        LoadLibraryFlags flags = LoadLibraryFlags.LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR
                                 | LoadLibraryFlags.LOAD_LIBRARY_SEARCH_SYSTEM32)
    {
        ValidatePath(path);
        ThrowIfNull(binder, nameof(binder));

        var canonicalPath = Path.GetFullPath(path);
        lock (_syncRoot)
        {
            if (_binding is not null)
            {
                if (!string.Equals(_loadedPath, canonicalPath, GetPathComparison()))
                {
                    throw new InvalidOperationException(
                        $"A different native library ('{_loadedPath}') is already bound. Restart the process to bind '{canonicalPath}'.");
                }

                return _binding;
            }

            var loaded = UnmanagedLibrary.LoadAndBind(
                canonicalPath,
                library =>
                {
#pragma warning disable CC0031 // Validated non-null above before entering the lock.
                    var binding = binder(library);
#pragma warning restore CC0031
#pragma warning disable IDE0270
                    if (binding is null)
                    {
                        throw new InvalidOperationException("ProcessPinnedLibrary binder callback returned null.");
                    }
#pragma warning restore IDE0270

                    return (Library: library, Binding: binding);
                },
                flags);

            _library = loaded.Library;
            _binding = loaded.Binding;
            _loadedPath = canonicalPath;
            return _binding;
        }
    }

    /// <summary>
    /// Attempts to retrieve the already-bound <typeparamref name="TBinding"/> without loading.
    /// </summary>
    /// <param name="binding">When this method returns <see langword="true"/>, the bound instance; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if loaded; otherwise <see langword="false"/>.</returns>
    public bool TryGetBinding([NotNullWhen(true)] out TBinding? binding)
    {
        lock (_syncRoot)
        {
            binding = _binding;
            return binding is not null;
        }
    }

    private static void ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Native library path cannot be null, empty, or whitespace.", nameof(path));
        }

#if NET10_0_OR_GREATER
        if (path.Contains('\0', StringComparison.Ordinal))
#else
        if (path.IndexOf('\0') >= 0)
#endif
        {
            throw new ArgumentException("Native library path cannot contain NUL characters.", nameof(path));
        }
    }

    private static StringComparison GetPathComparison() => NativePlatform.IsWindows
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private static void ThrowIfNull(
        object? value,
        string paramName)
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentNullException.ThrowIfNull(value, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }
}
