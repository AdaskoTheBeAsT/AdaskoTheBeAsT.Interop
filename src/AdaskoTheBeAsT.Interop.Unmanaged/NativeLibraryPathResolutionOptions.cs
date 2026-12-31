using System;
using System.Collections.Generic;
using System.IO;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Configures explicit inputs and filesystem probes for
/// <see cref="NativeLibraryPathResolver.Resolve(string, NativeLibraryPathResolutionOptions)"/>.
/// </summary>
public sealed class NativeLibraryPathResolutionOptions
{
    /// <summary>
    /// Gets or sets an optional explicit override path (full file path, relative path, directory containing
    /// the library file, or bare module name).
    /// </summary>
    public string? ConfiguredPath { get; init; }

    /// <summary>
    /// Gets or sets the application base directory used for default probing.
    /// Defaults to <see cref="AppContext.BaseDirectory"/> when <see langword="null"/> or empty.
    /// </summary>
    public string? BaseDirectory { get; init; }

    /// <summary>
    /// Gets or sets the primary runtime identifier (for example <c>ubuntu.24.04-x64</c>).
    /// When <see langword="null"/>, defaults to <see cref="NativeLibraryPathResolver.GetCurrentRuntimeIdentifier"/>.
    /// </summary>
    public string? RuntimeIdentifier { get; init; }

    /// <summary>
    /// Gets or sets the portable fallback runtime identifier (for example <c>linux-x64</c> or <c>linux-musl-x64</c>).
    /// When <see langword="null"/>, defaults to <see cref="NativeLibraryPathResolver.GetFallbackRuntimeIdentifier()"/>.
    /// </summary>
    public string? FallbackRuntimeIdentifier { get; init; }

    /// <summary>
    /// Gets or sets optional extra subdirectories (relative to <see cref="BaseDirectory"/>) or rooted directories
    /// to probe after the standard <c>runtimes/&lt;rid&gt;/native</c> and base-directory locations.
    /// </summary>
    public IEnumerable<string>? AdditionalProbeDirectories { get; init; }

    /// <summary>
    /// Gets or sets an optional file-existence probe predicate. Defaults to <see cref="File.Exists(string?)"/>.
    /// </summary>
    public Func<string, bool>? FileExists { get; init; }

    /// <summary>
    /// Gets or sets an optional directory-existence probe predicate. Defaults to <see cref="Directory.Exists(string?)"/>.
    /// </summary>
    public Func<string, bool>? DirectoryExists { get; init; }
}
