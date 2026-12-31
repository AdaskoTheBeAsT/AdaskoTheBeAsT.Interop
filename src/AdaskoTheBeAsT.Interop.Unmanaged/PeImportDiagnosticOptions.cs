using System.Collections.Generic;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Configures module resolution and filtering behavior for <see cref="PeImportDiagnostics"/>.
/// </summary>
public sealed class PeImportDiagnosticOptions
{
    /// <summary>
    /// Gets optional additional directories probed when an imported DLL cannot be loaded from default OS search paths
    /// (for example, <c>System32\forwarders</c> or <c>SysWOW64\forwarders</c> on Windows Nano Server).
    /// </summary>
    public IReadOnlyList<string> SearchDirectories { get; init; } = [];

    /// <summary>
    /// Gets optional directories whose present DLL files are treated as locally supplied companions and skipped
    /// during host OS import probing (for example, the vendor application directory or a private CRT directory).
    /// </summary>
    public IReadOnlyList<string> IgnoredModuleDirectories { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether delay-load imports (<c>IMAGE_DIRECTORY_ENTRY_DELAY_IMPORT</c>) should also be checked.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool IncludeDelayImports { get; init; }

    /// <summary>
    /// Gets optional PE header validation options used by <see cref="PeImportDiagnostics.FindUnresolvedImports(string, PeImportDiagnosticOptions?)"/>.
    /// Defaults to <see cref="PeImageValidationOptions.ForCurrentProcessArchitecture"/>.
    /// </summary>
    public PeImageValidationOptions? ValidationOptions { get; init; }

    /// <summary>
    /// Gets the <see cref="LoadLibraryFlags"/> passed to <c>LoadLibraryExW</c> when probing imported modules.
    /// Defaults to <see cref="LoadLibraryFlags.NONE"/> so OS forwarder resolution matches standard loader behavior.
    /// </summary>
    public LoadLibraryFlags LoadFlags { get; init; }
}
