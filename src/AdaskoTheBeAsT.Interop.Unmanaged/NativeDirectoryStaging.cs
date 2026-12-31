using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Provides validated assembly-relative directory resolution, worker directory naming,
/// and idempotent file/directory synchronization helpers for native library staging.
/// </summary>
public static class NativeDirectoryStaging
{
    /// <summary>
    /// Resolves a relative subdirectory adjacent to <paramref name="anchorAssembly"/> (falling back to
    /// <see cref="AppContext.BaseDirectory"/> when <see cref="Assembly.Location"/> is empty).
    /// </summary>
    /// <param name="anchorAssembly">Assembly whose directory anchors the lookup.</param>
    /// <param name="relativeFolderName">Non-rooted relative folder path without <c>..</c> traversal segments.</param>
    /// <param name="requireExists">
    /// When <see langword="true"/> (default), throws <see cref="DirectoryNotFoundException"/> if the resolved directory does not exist.
    /// </param>
    /// <returns>The full normalized directory path.</returns>
    [SuppressMessage("Security", "SCS0018", Justification = "Relative path traversal is explicitly validated before combining.")]
    [SuppressMessage("Security", "SEC0116", Justification = "Relative path traversal is explicitly validated before combining.")]
    [SuppressMessage("SingleFile", "IL3000", Justification = "Falls back to AppContext.BaseDirectory when Assembly.Location is empty in single-file deployments.")]
    public static string ResolveSiblingDirectory(
        Assembly anchorAssembly,
        string relativeFolderName,
        bool requireExists = true)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(anchorAssembly);
#else
        if (anchorAssembly is null)
        {
            throw new ArgumentNullException(nameof(anchorAssembly));
        }
#endif

        ValidateRelativePath(relativeFolderName, nameof(relativeFolderName));

        var assemblyLocation = anchorAssembly.Location;
        var anchorDirectory = !string.IsNullOrEmpty(assemblyLocation)
            ? Path.GetDirectoryName(assemblyLocation)
            : null;
        if (string.IsNullOrWhiteSpace(anchorDirectory))
        {
            anchorDirectory = AppContext.BaseDirectory;
        }

        var fullAnchorDirectory = Path.GetFullPath(anchorDirectory);
        var targetDirectory = Path.GetFullPath(Path.Combine(fullAnchorDirectory, relativeFolderName));
        if (requireExists && !Directory.Exists(targetDirectory))
        {
            throw new DirectoryNotFoundException($"Native library directory not found: '{targetDirectory}'.");
        }

        return targetDirectory;
    }

    /// <summary>
    /// Formats a sibling worker directory path (<c>&lt;baseDirectory&gt;_NN</c>) for a validated zero-based worker index.
    /// </summary>
    /// <param name="baseDirectory">Base native library directory path.</param>
    /// <param name="workerIndex">Zero-based worker index in <c>[0 .. maxWorkerIndex]</c>.</param>
    /// <param name="maxWorkerIndex">Inclusive upper bound for <paramref name="workerIndex"/> (default <c>99</c>).</param>
    /// <returns>The formatted sibling worker directory path.</returns>
    public static string FormatWorkerDirectoryPath(
        string baseDirectory,
        int workerIndex,
        int maxWorkerIndex = 99)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            throw new ArgumentException("Base library directory must not be empty.", nameof(baseDirectory));
        }

        if (maxWorkerIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxWorkerIndex),
                maxWorkerIndex,
                "Maximum worker index must be non-negative.");
        }

        if (workerIndex < 0 || workerIndex > maxWorkerIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(workerIndex),
                workerIndex,
                $"Worker index must be between 0 and {maxWorkerIndex.ToString(CultureInfo.InvariantCulture)}.");
        }

        var trimmed = baseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var suffix = workerIndex.ToString("D2", CultureInfo.InvariantCulture);
        return $"{trimmed}_{suffix}";
    }

    /// <summary>
    /// Copies <paramref name="sourceFilePath"/> to <paramref name="targetFilePath"/> when required by <paramref name="copyMode"/>,
    /// creating the parent directory of <paramref name="targetFilePath"/> when needed.
    /// </summary>
    /// <param name="sourceFilePath">Full or relative path to the source file.</param>
    /// <param name="targetFilePath">Full or relative path to the destination file.</param>
    /// <param name="copyMode">Copy policy controlling whether unchanged destination files are skipped.</param>
    /// <param name="skipIfMissing">
    /// When <see langword="true"/>, returns <see langword="false"/> if <paramref name="sourceFilePath"/> does not exist;
    /// when <see langword="false"/> (default), throws <see cref="FileNotFoundException"/>.
    /// </param>
    /// <returns><see langword="true"/> if the file was copied; <see langword="false"/> if skipped.</returns>
    [SuppressMessage("Security", "SCS0018", Justification = "Trusted internal native asset staging paths.")]
    [SuppressMessage("Security", "SEC0112", Justification = "Trusted internal native asset staging paths.")]
    [SuppressMessage("Security", "SEC0116", Justification = "Trusted internal native asset staging paths.")]
    public static bool SyncFileIfChanged(
        string sourceFilePath,
        string targetFilePath,
        CompanionCopyMode copyMode = CompanionCopyMode.CopyIfDifferentSizeOrTimestamp,
        bool skipIfMissing = false)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath))
        {
            throw new ArgumentException("Source file path must not be empty.", nameof(sourceFilePath));
        }

        if (string.IsNullOrWhiteSpace(targetFilePath))
        {
            throw new ArgumentException("Target file path must not be empty.", nameof(targetFilePath));
        }

        if (!File.Exists(sourceFilePath))
        {
            if (skipIfMissing)
            {
                return false;
            }

            throw new FileNotFoundException("Source native asset file was not found.", sourceFilePath);
        }

        var targetParent = Path.GetDirectoryName(targetFilePath);
        if (!string.IsNullOrEmpty(targetParent))
        {
            _ = Directory.CreateDirectory(targetParent);
        }

        if (copyMode == CompanionCopyMode.CopyIfDifferentSizeOrTimestamp && File.Exists(targetFilePath))
        {
            var sourceInfo = new FileInfo(sourceFilePath);
            var targetInfo = new FileInfo(targetFilePath);
            if (targetInfo.Length == sourceInfo.Length
                && targetInfo.LastWriteTimeUtc == sourceInfo.LastWriteTimeUtc)
            {
                return false;
            }
        }

        File.Copy(sourceFilePath, targetFilePath, overwrite: true);
        return true;
    }

    /// <summary>
    /// Synchronizes files from <paramref name="sourceDirectory"/> into <paramref name="targetDirectory"/>
    /// according to <paramref name="copyMode"/>.
    /// </summary>
    /// <param name="sourceDirectory">Source directory path.</param>
    /// <param name="targetDirectory">Target directory path.</param>
    /// <param name="recursive">When <see langword="true"/> (default), synchronizes subdirectories recursively.</param>
    /// <param name="copyMode">Copy policy controlling whether unchanged destination files are skipped.</param>
    /// <param name="skipIfMissing">
    /// When <see langword="true"/>, returns <c>0</c> if <paramref name="sourceDirectory"/> does not exist;
    /// when <see langword="false"/> (default), throws <see cref="DirectoryNotFoundException"/>.
    /// </param>
    /// <returns>The number of files copied.</returns>
    [SuppressMessage("Security", "SCS0018", Justification = "Trusted internal native asset staging paths.")]
    [SuppressMessage("Security", "SEC0112", Justification = "Trusted internal native asset staging paths.")]
    [SuppressMessage("Security", "SEC0116", Justification = "Trusted internal native asset staging paths.")]
    public static int SyncDirectoryIfChanged(
        string sourceDirectory,
        string targetDirectory,
        bool recursive = true,
        CompanionCopyMode copyMode = CompanionCopyMode.CopyIfDifferentSizeOrTimestamp,
        bool skipIfMissing = false)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory))
        {
            throw new ArgumentException("Source directory path must not be empty.", nameof(sourceDirectory));
        }

        if (string.IsNullOrWhiteSpace(targetDirectory))
        {
            throw new ArgumentException("Target directory path must not be empty.", nameof(targetDirectory));
        }

        if (!Directory.Exists(sourceDirectory))
        {
            if (skipIfMissing)
            {
                return 0;
            }

            throw new DirectoryNotFoundException($"Source native asset directory not found: '{sourceDirectory}'.");
        }

        _ = Directory.CreateDirectory(targetDirectory);
        var copiedCount = 0;

        foreach (var filePath in Directory.GetFiles(sourceDirectory))
        {
            var fileName = Path.GetFileName(filePath);
            if (SyncFileIfChanged(filePath, Path.Combine(targetDirectory, fileName), copyMode, skipIfMissing: false))
            {
                copiedCount++;
            }
        }

        if (recursive)
        {
            foreach (var subDirectory in Directory.GetDirectories(sourceDirectory))
            {
                var directoryName = Path.GetFileName(subDirectory);
                copiedCount += SyncDirectoryIfChanged(
                    subDirectory,
                    Path.Combine(targetDirectory, directoryName),
                    recursive: true,
                    copyMode,
                    skipIfMissing: false);
            }
        }

        return copiedCount;
    }

    private static void ValidateRelativePath(
        string relativePath,
        string paramName)
    {
#pragma warning disable CA2249,MA0001
        if (string.IsNullOrWhiteSpace(relativePath)
            || relativePath.IndexOf('\0') >= 0)
        {
            throw new ArgumentException("Relative folder path cannot be empty or contain NUL.", paramName);
        }
#pragma warning restore CA2249,MA0001

        if (Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("Relative folder path cannot be rooted.", paramName);
        }

        var segments = relativePath.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (Array.Exists(segments, static segment => string.Equals(segment, "..", StringComparison.Ordinal)))
        {
            throw new ArgumentException("Relative folder path cannot contain parent traversal ('..') segments.", paramName);
        }
    }
}
