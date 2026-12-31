using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Describes a runtime IAT ordinal import redirection to a named export in a Windows system module.
/// </summary>
public sealed class PeImportOrdinalRedirect
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PeImportOrdinalRedirect"/> class.
    /// </summary>
    /// <param name="ordinal">Non-zero 16-bit import ordinal in the source module's import table.</param>
    /// <param name="targetSystemModuleName">Bare Windows system module filename (for example <c>"kernel32.dll"</c>).</param>
    /// <param name="targetExportName">Case-sensitive ASCII export name in <paramref name="targetSystemModuleName"/>.</param>
    public PeImportOrdinalRedirect(
        ushort ordinal,
        string targetSystemModuleName,
        string targetExportName)
    {
        if (ordinal == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, "Import ordinal must be non-zero.");
        }

        PeNameValidator.ValidateModuleNameArgument(targetSystemModuleName, nameof(targetSystemModuleName));
        PeNameValidator.ValidateSymbolNameArgument(targetExportName, nameof(targetExportName));

        Ordinal = ordinal;
        TargetSystemModuleName = targetSystemModuleName;
        TargetExportName = targetExportName;
    }

    /// <summary>
    /// Gets the non-zero 16-bit import ordinal to redirect.
    /// </summary>
    public ushort Ordinal { get; }

    /// <summary>
    /// Gets the target Windows system module filename supplying the replacement export.
    /// </summary>
    public string TargetSystemModuleName { get; }

    /// <summary>
    /// Gets the case-sensitive ASCII export name in <see cref="TargetSystemModuleName"/>.
    /// </summary>
    public string TargetExportName { get; }
}
