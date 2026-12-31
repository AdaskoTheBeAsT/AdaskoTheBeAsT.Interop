using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Resolves cross-platform native dynamic library filenames and paths across configured overrides,
/// RID-specific <c>runtimes/&lt;rid&gt;/native</c> layouts (including Alpine/musl Linux detection),
/// the application base directory, and optional extra probe directories.
/// </summary>
public static class NativeLibraryPathResolver
{
    /// <summary>
    /// Formats a platform-appropriate shared library filename for the current operating system.
    /// </summary>
    /// <param name="libraryName">
    /// Bare library base name (for example <c>"yara_x_capi"</c>) or an already-formatted platform filename
    /// without directory separators.
    /// </param>
    /// <param name="prependUnixLibPrefix">
    /// When <see langword="true"/> (default), prepends <c>"lib"</c> on Linux and macOS when
    /// <paramref name="libraryName"/> does not already carry a Unix shared-library extension.
    /// Pass <see langword="false"/> for library names that already include a <c>"lib"</c> prefix
    /// across all platforms (for example <c>"librdkafka"</c>).
    /// </param>
    /// <returns>The platform-formatted shared library filename.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="libraryName"/> is null, empty, whitespace-only, contains NUL,
    /// contains path or drive separators, or is <c>"."</c> or <c>".."</c>.
    /// </exception>
    public static string FormatLibraryFileName(
        string libraryName,
        bool prependUnixLibPrefix = true) =>
        FormatLibraryFileName(
            libraryName,
            IsWindows(),
            IsMacOS(),
            prependUnixLibPrefix);

    /// <summary>
    /// Formats a platform-appropriate shared library filename for the specified operating system flags.
    /// </summary>
    /// <param name="libraryName">
    /// Bare library base name or an already-formatted platform filename without directory separators.
    /// </param>
    /// <param name="isWindows"><see langword="true"/> to format a Windows <c>.dll</c> filename.</param>
    /// <param name="isMacOs"><see langword="true"/> to format a macOS <c>.dylib</c> filename when <paramref name="isWindows"/> is <see langword="false"/>.</param>
    /// <param name="prependUnixLibPrefix">
    /// When <see langword="true"/>, prepends <c>"lib"</c> on Linux and macOS when <paramref name="libraryName"/>
    /// does not already carry a Unix shared-library extension.
    /// </param>
    /// <returns>The formatted shared library filename.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="libraryName"/> is null, empty, whitespace-only, contains NUL,
    /// contains path or drive separators, or is <c>"."</c> or <c>".."</c>.
    /// </exception>
    public static string FormatLibraryFileName(
        string libraryName,
        bool isWindows,
        bool isMacOs,
        bool prependUnixLibPrefix = true)
    {
        ValidateBareFileName(libraryName, nameof(libraryName));

        if (isWindows)
        {
            return libraryName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                ? libraryName
                : libraryName + ".dll";
        }

        if (isMacOs)
        {
            if (libraryName.EndsWith(".dylib", StringComparison.OrdinalIgnoreCase))
            {
                return libraryName;
            }

            return prependUnixLibPrefix
                ? "lib" + libraryName + ".dylib"
                : libraryName + ".dylib";
        }

        if (libraryName.EndsWith(".so", StringComparison.OrdinalIgnoreCase)
            || ContainsIgnoreCase(libraryName, ".so."))
        {
            return libraryName;
        }

        return prependUnixLibPrefix
            ? "lib" + libraryName + ".so"
            : libraryName + ".so";
    }

    /// <summary>
    /// Determines whether <paramref name="runtimeIdentifier"/> denotes a musl-based Linux runtime
    /// (such as <c>linux-musl-x64</c> or <c>alpine-x64</c>).
    /// </summary>
    /// <param name="runtimeIdentifier">Runtime identifier to inspect.</param>
    /// <returns><see langword="true"/> if the RID represents a musl/Alpine Linux environment; otherwise <see langword="false"/>.</returns>
    public static bool IsMuslRuntimeIdentifier(string? runtimeIdentifier)
    {
        if (runtimeIdentifier is null
            || string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            return false;
        }

        return ContainsIgnoreCase(runtimeIdentifier, "musl")
               || runtimeIdentifier.StartsWith("alpine", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Detects whether the current host filesystem appears to be a musl-based Linux distribution
    /// for <paramref name="processArchitecture"/> by probing the architecture's musl and glibc dynamic loaders.
    /// </summary>
    /// <param name="processArchitecture">Target CPU architecture.</param>
    /// <returns>
    /// <see langword="true"/> when the musl dynamic loader is present and the corresponding glibc dynamic loader
    /// is absent; otherwise <see langword="false"/>.
    /// </returns>
    public static bool DetectMuslLinux(Architecture processArchitecture) =>
        DetectMuslLinux(processArchitecture, File.Exists);

    /// <summary>
    /// Detects whether a Linux environment uses musl libc for <paramref name="processArchitecture"/>
    /// using the supplied <paramref name="fileExists"/> predicate.
    /// </summary>
    /// <param name="processArchitecture">Target CPU architecture.</param>
    /// <param name="fileExists">Predicate that tests whether a dynamic loader path exists.</param>
    /// <returns>
    /// <see langword="true"/> when the musl dynamic loader exists and the corresponding glibc loader does not;
    /// otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fileExists"/> is <see langword="null"/>.</exception>
    public static bool DetectMuslLinux(
        Architecture processArchitecture,
        Func<string, bool> fileExists)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(fileExists);
#else
        if (fileExists is null)
        {
            throw new ArgumentNullException(nameof(fileExists));
        }
#endif

        var (muslLoader, glibcLoader) = processArchitecture switch
        {
            Architecture.X64 => ("/lib/ld-musl-x86_64.so.1", "/lib64/ld-linux-x86-64.so.2"),
            Architecture.Arm64 => ("/lib/ld-musl-aarch64.so.1", "/lib/ld-linux-aarch64.so.1"),
            Architecture.X86 => ("/lib/ld-musl-i386.so.1", "/lib/ld-linux.so.2"),
            Architecture.Arm => ("/lib/ld-musl-armhf.so.1", "/lib/ld-linux-armhf.so.3"),
            _ => (null, null),
        };

#pragma warning disable CC0031 // Validated non-null above.
        return muslLoader is not null
               && fileExists(muslLoader)
               && (glibcLoader is null || !fileExists(glibcLoader));
#pragma warning restore CC0031
    }

    /// <summary>
    /// Gets the current process runtime identifier, falling back to a portable RID on .NET Framework
    /// where <c>RuntimeInformation.RuntimeIdentifier</c> is unavailable.
    /// </summary>
    /// <returns>The current runtime identifier string.</returns>
    public static string GetCurrentRuntimeIdentifier()
    {
#if NET10_0_OR_GREATER
        return RuntimeInformation.RuntimeIdentifier;
#else
        return GetFallbackRuntimeIdentifier();
#endif
    }

    /// <summary>
    /// Computes the portable fallback runtime identifier (for example <c>win-x64</c>, <c>linux-x64</c>,
    /// <c>linux-musl-x64</c>, or <c>osx-arm64</c>) for the current process.
    /// </summary>
    /// <returns>The portable fallback runtime identifier.</returns>
    public static string GetFallbackRuntimeIdentifier()
    {
        var isWindows = IsWindows();
        var isMacOs = IsMacOS();
        var processArchitecture = RuntimeInformation.ProcessArchitecture;
#if NET10_0_OR_GREATER
        var runtimeIdentifier = RuntimeInformation.RuntimeIdentifier;
#else
        const string? runtimeIdentifier = null;
#endif
        var isMuslLinux = !isWindows
                          && !isMacOs
                          && (IsMuslRuntimeIdentifier(runtimeIdentifier) || DetectMuslLinux(processArchitecture));

        return GetFallbackRuntimeIdentifier(
            isWindows,
            isMacOs,
            processArchitecture,
            runtimeIdentifier,
            isMuslLinux);
    }

    /// <summary>
    /// Computes the portable fallback runtime identifier from explicit platform parameters.
    /// </summary>
    /// <param name="isWindows"><see langword="true"/> when targeting Windows.</param>
    /// <param name="isMacOs"><see langword="true"/> when targeting macOS (ignored when <paramref name="isWindows"/> is <see langword="true"/>).</param>
    /// <param name="processArchitecture">Process CPU architecture.</param>
    /// <param name="runtimeIdentifier">Optional current runtime identifier used to detect musl/Alpine tokens.</param>
    /// <param name="isMuslLinux">Explicit flag indicating a musl-based Linux environment.</param>
    /// <returns>The portable fallback runtime identifier (for example <c>linux-musl-x64</c>).</returns>
    public static string GetFallbackRuntimeIdentifier(
        bool isWindows,
        bool isMacOs,
        Architecture processArchitecture,
        string? runtimeIdentifier = null,
        bool isMuslLinux = false)
    {
        var os = GetOsToken(isWindows, isMacOs, runtimeIdentifier, isMuslLinux);
        var arch = GetArchitectureToken(processArchitecture);
        return os + "-" + arch;
    }

    /// <summary>
    /// Builds the ordered list of candidate filesystem paths probed when resolving a native library
    /// without an explicit configured path override.
    /// </summary>
    /// <param name="baseDirectory">Application base directory (typically <see cref="AppContext.BaseDirectory"/>).</param>
    /// <param name="fileName">Platform-specific library filename (without directory separators).</param>
    /// <param name="runtimeIdentifier">Primary runtime identifier (for example <c>ubuntu.24.04-x64</c>).</param>
    /// <param name="fallbackRuntimeIdentifier">Portable fallback runtime identifier (for example <c>linux-x64</c>).</param>
    /// <param name="additionalProbeDirectories">
    /// Optional additional subdirectories (resolved relative to <paramref name="baseDirectory"/>) or rooted directories
    /// to probe after <paramref name="baseDirectory"/>.
    /// </param>
    /// <returns>Ordered, deduplicated candidate paths.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="baseDirectory"/> or <paramref name="fileName"/> is invalid, or when an entry in
    /// <paramref name="additionalProbeDirectories"/> contains a NUL character.
    /// </exception>
    public static IReadOnlyList<string> GetSearchCandidates(
        string baseDirectory,
        string fileName,
        string? runtimeIdentifier,
        string? fallbackRuntimeIdentifier,
        IEnumerable<string>? additionalProbeDirectories = null)
    {
        ValidatePathArgument(baseDirectory, nameof(baseDirectory));
        ValidateBareFileName(fileName, nameof(fileName));
        ValidateOptionalNoNull(runtimeIdentifier, nameof(runtimeIdentifier));
        ValidateOptionalNoNull(fallbackRuntimeIdentifier, nameof(fallbackRuntimeIdentifier));

        var candidates = new List<string>(4);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (runtimeIdentifier is not null && !string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            var rid = runtimeIdentifier.Trim();
            AddCandidate(candidates, seen, Path.Combine(baseDirectory, "runtimes", rid, "native", fileName));
        }

        if (fallbackRuntimeIdentifier is not null && !string.IsNullOrWhiteSpace(fallbackRuntimeIdentifier))
        {
            var fallbackRid = fallbackRuntimeIdentifier.Trim();
            AddCandidate(candidates, seen, Path.Combine(baseDirectory, "runtimes", fallbackRid, "native", fileName));
        }

        AddCandidate(candidates, seen, Path.Combine(baseDirectory, fileName));

        if (additionalProbeDirectories is not null)
        {
            foreach (var directory in additionalProbeDirectories)
            {
                if (directory is null || string.IsNullOrWhiteSpace(directory))
                {
                    continue;
                }

                ValidateOptionalNoNull(directory, nameof(additionalProbeDirectories));
                var trimmedDirectory = directory.Trim();
                AddCandidate(candidates, seen, Path.Combine(baseDirectory, trimmedDirectory, fileName));
            }
        }

        return candidates;
    }

    /// <summary>
    /// Resolves the path (or bare OS-loader filename) for <paramref name="fileName"/> using the current
    /// application base directory and runtime identifiers.
    /// </summary>
    /// <param name="fileName">Platform-specific native library filename (for example <c>"yara_x_capi.dll"</c>).</param>
    /// <param name="configuredPath">
    /// Optional explicit override path. May be a full file path, a relative path, a directory path containing
    /// <paramref name="fileName"/>, or a bare module name.
    /// </param>
    /// <param name="additionalProbeDirectories">
    /// Optional extra subdirectories under <see cref="AppContext.BaseDirectory"/> (or rooted directories) to probe
    /// after the standard <c>runtimes/&lt;rid&gt;/native</c> and base-directory locations.
    /// </param>
    /// <returns>
    /// The resolved full filesystem path when a configured path with directory components is supplied or an existing
    /// candidate file is found; otherwise the bare filename for OS dynamic-loader lookup.
    /// </returns>
    public static string Resolve(
        string fileName,
        string? configuredPath = null,
        IEnumerable<string>? additionalProbeDirectories = null) =>
        Resolve(
            fileName,
            new NativeLibraryPathResolutionOptions
            {
                ConfiguredPath = configuredPath,
                AdditionalProbeDirectories = additionalProbeDirectories,
            });

    /// <summary>
    /// Resolves the path (or bare OS-loader filename) for <paramref name="fileName"/> using explicit
    /// <paramref name="options"/> for directories, runtime identifiers, and filesystem probe delegates.
    /// </summary>
    /// <param name="fileName">Platform-specific native library filename without directory separators.</param>
    /// <param name="options">Resolution inputs and optional filesystem probe overrides.</param>
    /// <returns>The resolved filesystem path or bare filename.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="fileName"/> is invalid or configured path/directory inputs contain NUL characters.
    /// </exception>
    [SuppressMessage(
        "Security",
        "SCS0018:Potential Path Traversal vulnerability",
        Justification = "Trusted application configuration controls the native library path and probe directories.")]
    public static string Resolve(
        string fileName,
        NativeLibraryPathResolutionOptions options)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(options);
#else
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
#endif

        ValidateBareFileName(fileName, nameof(fileName));

        var baseDirectory = options.BaseDirectory is { Length: > 0 } configuredBase
            ? configuredBase
            : AppContext.BaseDirectory;
        ValidatePathArgument(baseDirectory, nameof(options));
        ValidateOptionalNoNull(options.ConfiguredPath, nameof(options));

        if (options.ConfiguredPath is not null && !string.IsNullOrWhiteSpace(options.ConfiguredPath))
        {
            return ResolveConfiguredPath(
                options.ConfiguredPath,
                fileName,
                options.DirectoryExists ?? Directory.Exists);
        }

        var candidates = GetSearchCandidates(
            baseDirectory,
            fileName,
            options.RuntimeIdentifier ?? GetCurrentRuntimeIdentifier(),
            options.FallbackRuntimeIdentifier ?? GetFallbackRuntimeIdentifier(),
            options.AdditionalProbeDirectories);

        var probeFile = options.FileExists ?? File.Exists;
        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
#pragma warning disable CC0031 // probeFile defaults to File.Exists and is guaranteed non-null.
            if (probeFile(candidate))
#pragma warning restore CC0031
            {
                return Path.GetFullPath(candidate);
            }
        }

        return fileName;
    }

    [SuppressMessage(
        "Security",
        "SCS0018:Potential Path Traversal vulnerability",
        Justification = "Trusted application configuration controls the native library path.")]
    private static string ResolveConfiguredPath(
        string configuredPath,
        string fileName,
        Func<string, bool> probeDirectory)
    {
        var candidate = configuredPath.Trim();
#pragma warning disable CC0031 // Caller guarantees non-null probeDirectory.
        if (probeDirectory(candidate))
#pragma warning restore CC0031
        {
            candidate = Path.Combine(candidate, fileName);
        }

        if (Path.IsPathRooted(candidate)
            || ContainsChar(candidate, Path.DirectorySeparatorChar)
            || ContainsChar(candidate, Path.AltDirectorySeparatorChar))
        {
            return Path.GetFullPath(candidate);
        }

        return candidate;
    }

    private static void AddCandidate(
        List<string> candidates,
        HashSet<string> seen,
        string candidate)
    {
        if (seen.Add(candidate))
        {
            candidates.Add(candidate);
        }
    }

    private static string GetOsToken(
        bool isWindows,
        bool isMacOs,
        string? runtimeIdentifier,
        bool isMuslLinux)
    {
        if (isWindows)
        {
            return "win";
        }

        if (isMacOs)
        {
            return "osx";
        }

        return isMuslLinux || IsMuslRuntimeIdentifier(runtimeIdentifier)
            ? "linux-musl"
            : "linux";
    }

    private static string GetArchitectureToken(Architecture processArchitecture) =>
        processArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            Architecture.Arm => "arm",
#if NET10_0_OR_GREATER
            Architecture.S390x => "s390x",
            Architecture.Ppc64le => "ppc64le",
            Architecture.LoongArch64 => "loongarch64",
            Architecture.Armv6 => "armv6",
            Architecture.RiscV64 => "riscv64",
#endif
            _ => "x64",
        };

    private static bool IsWindows()
    {
#if NET10_0_OR_GREATER
        return OperatingSystem.IsWindows();
#else
        return RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
#endif
    }

    private static bool IsMacOS()
    {
#if NET10_0_OR_GREATER
        return OperatingSystem.IsMacOS();
#else
        return RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
#endif
    }

    private static bool ContainsIgnoreCase(
        string value,
        string token)
    {
#if NET10_0_OR_GREATER
        return value.Contains(token, StringComparison.OrdinalIgnoreCase);
#else
        return value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
#endif
    }

    private static bool ContainsChar(
        string value,
        char ch)
    {
#if NET10_0_OR_GREATER
        return value.Contains(ch, StringComparison.Ordinal);
#else
        return value.IndexOf(ch) >= 0;
#endif
    }

    private static void ValidatePathArgument(
        string? value,
        string paramName)
    {
        if (value is null || string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be null or whitespace.", paramName);
        }

        if (ContainsChar(value, '\0'))
        {
            throw new ArgumentException("Value cannot contain a NUL character.", paramName);
        }
    }

    private static void ValidateBareFileName(
        string? value,
        string paramName)
    {
        ValidatePathArgument(value, paramName);

        if (ContainsChar(value!, '/')
            || ContainsChar(value!, '\\')
            || ContainsChar(value!, ':')
            || string.Equals(value, ".", StringComparison.Ordinal)
            || string.Equals(value, "..", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Library filename must be a bare file name without directory or drive separators.",
                paramName);
        }
    }

    private static void ValidateOptionalNoNull(
        string? value,
        string paramName)
    {
        if (value is not null && ContainsChar(value, '\0'))
        {
            throw new ArgumentException("Value cannot contain a NUL character.", paramName);
        }
    }
}
