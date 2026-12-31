using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable SA1121 // Match existing IntPtr signatures across Windows P/Invoke wrappers.

/// <summary>
/// Windows-only static PE import resolution diagnostics that probe imported modules, named exports,
/// and ordinal exports against the current host OS (including optional Nano Server forwarder directories).
/// </summary>
#if NET10_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public static class PeImportDiagnostics
{
    /// <summary>
    /// Inspects the PE image at <paramref name="filePath"/> and reports all imported modules, symbols, and ordinals
    /// that cannot be resolved on the current Windows host.
    /// </summary>
    /// <param name="filePath">Path to the PE32 or PE32+ image to inspect.</param>
    /// <param name="options">Optional diagnostic probing and filtering options.</param>
    /// <returns>An immutable list of unresolved imports in descriptor/thunk order.</returns>
    public static IReadOnlyList<PeUnresolvedImport> FindUnresolvedImports(
        string filePath,
        PeImportDiagnosticOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be null or whitespace.", nameof(filePath));
        }

        EnsureWindowsPlatform();
        var effective = options ?? new PeImportDiagnosticOptions();
        var validation = effective.ValidationOptions ?? PeImageValidationOptions.ForCurrentProcessArchitecture();
        var editor = PeImageEditor.FromFile(filePath, validation);
        return FindUnresolvedImportsCore(editor, filePath, effective);
    }

    /// <summary>
    /// Inspects the loaded <paramref name="editor"/> image and reports all imported modules, symbols, and ordinals
    /// that cannot be resolved on the current Windows host.
    /// </summary>
    /// <param name="editor">Validated <see cref="PeImageEditor"/> instance.</param>
    /// <param name="imageLabel">Diagnostic path or filename label recorded on returned <see cref="PeUnresolvedImport"/> entries.</param>
    /// <param name="options">Optional diagnostic probing and filtering options.</param>
    /// <returns>An immutable list of unresolved imports in descriptor/thunk order.</returns>
    public static IReadOnlyList<PeUnresolvedImport> FindUnresolvedImports(
        PeImageEditor editor,
        string imageLabel,
        PeImportDiagnosticOptions? options = null)
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(editor);
#endif
#if NET472_OR_GREATER
        if (editor is null)
        {
            throw new ArgumentNullException(nameof(editor));
        }
#endif
        if (string.IsNullOrWhiteSpace(imageLabel))
        {
            throw new ArgumentException("Image label cannot be null or whitespace.", nameof(imageLabel));
        }

        EnsureWindowsPlatform();
        return FindUnresolvedImportsCore(editor, imageLabel, options ?? new PeImportDiagnosticOptions());
    }

    private static IReadOnlyList<PeUnresolvedImport> FindUnresolvedImportsCore(
        PeImageEditor editor,
        string imageLabel,
        PeImportDiagnosticOptions options)
    {
        var symbols = CollectTargetSymbols(editor, options.IncludeDelayImports);
        if (symbols.Count == 0)
        {
            return [];
        }

        var unresolved = new List<PeUnresolvedImport>();
        var probedModules = new Dictionary<string, (IntPtr Handle, int ErrorCode)>(StringComparer.OrdinalIgnoreCase);
        var ownedHandles = new List<IntPtr>();
        var reportedMissingDescriptors = new HashSet<long>();

        try
        {
            for (var i = 0; i < symbols.Count; i++)
            {
                InspectSingleSymbol(
                    symbols[i],
                    imageLabel,
                    options,
                    probedModules,
                    ownedHandles,
                    reportedMissingDescriptors,
                    unresolved);
            }
        }
        finally
        {
            for (var i = ownedHandles.Count - 1; i >= 0; i--)
            {
                _ = WindowsNativeMethods.FreeLibrary(ownedHandles[i]);
            }
        }

        return unresolved;
    }

    private static List<PeImportedSymbol> CollectTargetSymbols(
        PeImageEditor editor,
        bool includeDelayImports)
    {
        var ordinary = editor.GetImportedSymbols();
        if (!includeDelayImports)
        {
            return [.. ordinary];
        }

        var delay = editor.GetDelayImportedSymbols();
        var combined = new List<PeImportedSymbol>(ordinary.Count + delay.Count);
        combined.AddRange(ordinary);
        combined.AddRange(delay);
        return combined;
    }

    private static void InspectSingleSymbol(
        PeImportedSymbol symbol,
        string imageLabel,
        PeImportDiagnosticOptions options,
        Dictionary<string, (IntPtr Handle, int ErrorCode)> probedModules,
        List<IntPtr> ownedHandles,
        HashSet<long> reportedMissingDescriptors,
        List<PeUnresolvedImport> unresolved)
    {
        if (IsIgnoredLocalModule(symbol.ModuleName, options.IgnoredModuleDirectories))
        {
            return;
        }

        if (!probedModules.TryGetValue(symbol.ModuleName, out var module))
        {
            module = ProbeModule(symbol.ModuleName, options.SearchDirectories, options.LoadFlags, ownedHandles);
            probedModules.Add(symbol.ModuleName, module);
        }

        if (module.Handle == IntPtr.Zero)
        {
            var descriptorKey = ((long)symbol.DescriptorIndex << 1) | (symbol.IsDelayImport ? 1L : 0L);
            if (reportedMissingDescriptors.Add(descriptorKey))
            {
                unresolved.Add(
                    new PeUnresolvedImport
                    {
                        ImagePath = imageLabel,
                        ModuleName = symbol.ModuleName,
                        Kind = PeUnresolvedImportKind.MissingModule,
                        DescriptorIndex = symbol.DescriptorIndex,
                        IsDelayImport = symbol.IsDelayImport,
                        Win32ErrorCode = module.ErrorCode,
                    });
            }

            return;
        }

        CheckExportResolution(symbol, imageLabel, module.Handle, unresolved);
    }

    private static void CheckExportResolution(
        PeImportedSymbol symbol,
        string imageLabel,
        IntPtr moduleHandle,
        List<PeUnresolvedImport> unresolved)
    {
        if (symbol.IsOrdinal)
        {
            var ordinal = symbol.Ordinal.GetValueOrDefault();
            var proc = WindowsNativeMethods.GetProcAddressByOrdinal(moduleHandle, new IntPtr(ordinal));
            if (proc == IntPtr.Zero)
            {
                unresolved.Add(
                    new PeUnresolvedImport
                    {
                        ImagePath = imageLabel,
                        ModuleName = symbol.ModuleName,
                        Kind = PeUnresolvedImportKind.MissingOrdinal,
                        Ordinal = ordinal,
                        IatRva = symbol.IatRva,
                        DescriptorIndex = symbol.DescriptorIndex,
                        IsDelayImport = symbol.IsDelayImport,
                    });
            }

            return;
        }

        if (symbol.SymbolName is not null)
        {
            var proc = WindowsNativeMethods.GetProcAddress(moduleHandle, symbol.SymbolName);
            if (proc == IntPtr.Zero)
            {
                unresolved.Add(
                    new PeUnresolvedImport
                    {
                        ImagePath = imageLabel,
                        ModuleName = symbol.ModuleName,
                        Kind = PeUnresolvedImportKind.MissingSymbol,
                        SymbolName = symbol.SymbolName,
                        ImportByNameRva = symbol.ImportByNameRva,
                        IatRva = symbol.IatRva,
                        DescriptorIndex = symbol.DescriptorIndex,
                        IsDelayImport = symbol.IsDelayImport,
                    });
            }
        }
    }

    [SuppressMessage(
        "Security",
        "SCS0018",
        Justification = "Module names are validated PE bare DLL names combined with caller-configured directories.")]
    private static bool IsIgnoredLocalModule(
        string moduleName,
        IReadOnlyList<string> ignoredDirectories)
    {
        for (var i = 0; i < ignoredDirectories.Count; i++)
        {
            var directory = ignoredDirectories[i];
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            if (File.Exists(Path.Combine(directory, moduleName)))
            {
                return true;
            }
        }

        return false;
    }

    [SuppressMessage(
        "Security",
        "SCS0018",
        Justification = "Module names are validated PE bare DLL names probed against caller-configured search directories.")]
    private static (IntPtr Handle, int ErrorCode) ProbeModule(
        string moduleName,
        IReadOnlyList<string> searchDirectories,
        LoadLibraryFlags loadFlags,
        List<IntPtr> ownedHandles)
    {
        // Increment the loader refcount (dwFlags = 0) and release via ownedHandles so a concurrent
        // FreeLibrary on another thread cannot unmap the module before GetProcAddress completes.
        if (WindowsNativeMethods.GetModuleHandleExByNameW(
                WindowsNativeMethods.GetModuleHandleExFlagNone,
                moduleName,
                out var existingHandle)
            && existingHandle != IntPtr.Zero)
        {
            ownedHandles.Add(existingHandle);
            return (existingHandle, 0);
        }

        var loaded = WindowsNativeMethods.LoadLibraryEx(moduleName, IntPtr.Zero, loadFlags);
        if (loaded != IntPtr.Zero)
        {
            ownedHandles.Add(loaded);
            return (loaded, 0);
        }

        var lastError = Marshal.GetLastWin32Error();
        var candidateLoadFlags = loadFlags == LoadLibraryFlags.NONE
            ? LoadLibraryFlags.LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LoadLibraryFlags.LOAD_LIBRARY_SEARCH_DEFAULT_DIRS
            : loadFlags;
        for (var i = 0; i < searchDirectories.Count; i++)
        {
            var directory = searchDirectories[i];
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            var candidatePath = Path.GetFullPath(Path.Combine(directory, moduleName));
            if (!File.Exists(candidatePath))
            {
                continue;
            }

            loaded = WindowsNativeMethods.LoadLibraryEx(candidatePath, IntPtr.Zero, candidateLoadFlags);
            if (loaded != IntPtr.Zero)
            {
                ownedHandles.Add(loaded);
                return (loaded, 0);
            }

            lastError = Marshal.GetLastWin32Error();
        }

        return (IntPtr.Zero, lastError);
    }

    private static void EnsureWindowsPlatform()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
#else
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
#endif
        {
            throw new PlatformNotSupportedException("PeImportDiagnostics is supported only on Windows.");
        }
    }
}
