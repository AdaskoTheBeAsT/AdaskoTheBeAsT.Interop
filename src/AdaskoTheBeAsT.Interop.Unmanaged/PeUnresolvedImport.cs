using System.Globalization;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Describes a single unresolved PE import module, symbol, or ordinal reported by <see cref="PeImportDiagnostics"/>.
/// </summary>
public sealed class PeUnresolvedImport
{
    internal PeUnresolvedImport()
    {
    }

    /// <summary>
    /// Gets the path or diagnostic label of the inspected PE image.
    /// </summary>
    public string ImagePath { get; internal init; } = string.Empty;

    /// <summary>
    /// Gets the imported module name that failed resolution.
    /// </summary>
    public string ModuleName { get; internal init; } = string.Empty;

    /// <summary>
    /// Gets the failure classification.
    /// </summary>
    public PeUnresolvedImportKind Kind { get; internal init; }

    /// <summary>
    /// Gets the missing ASCII symbol name when <see cref="Kind"/> is <see cref="PeUnresolvedImportKind.MissingSymbol"/>.
    /// </summary>
    public string? SymbolName { get; internal init; }

    /// <summary>
    /// Gets the missing 16-bit ordinal when <see cref="Kind"/> is <see cref="PeUnresolvedImportKind.MissingOrdinal"/>.
    /// </summary>
    public ushort? Ordinal { get; internal init; }

    /// <summary>
    /// Gets the RVA of the <c>IMAGE_IMPORT_BY_NAME</c> entry when <see cref="Kind"/> is <see cref="PeUnresolvedImportKind.MissingSymbol"/>.
    /// </summary>
    public uint ImportByNameRva { get; internal init; }

    /// <summary>
    /// Gets the RVA of the corresponding IAT slot, or <c>0</c> when unavailable.
    /// </summary>
    public uint IatRva { get; internal init; }

    /// <summary>
    /// Gets the zero-based descriptor index in the PE import or delay-import table.
    /// </summary>
    public int DescriptorIndex { get; internal init; }

    /// <summary>
    /// Gets a value indicating whether the unresolved import came from the delay-import directory.
    /// </summary>
    public bool IsDelayImport { get; internal init; }

    /// <summary>
    /// Gets the Win32 error code returned when loading the module failed (<c>0</c> for missing exports).
    /// </summary>
    public int Win32ErrorCode { get; internal init; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Kind switch
        {
            PeUnresolvedImportKind.MissingModule => string.Format(
                CultureInfo.InvariantCulture,
                "[MISSING-DLL] {0} -> desc[{1}] '{2}' (err={3})",
                ImagePath,
                DescriptorIndex,
                ModuleName,
                Win32ErrorCode),
            PeUnresolvedImportKind.MissingOrdinal => string.Format(
                CultureInfo.InvariantCulture,
                "[MISSING-ORD] {0} -> {1}!#{2} (desc[{3}], iatRva=0x{4:X})",
                ImagePath,
                ModuleName,
                Ordinal.GetValueOrDefault(),
                DescriptorIndex,
                IatRva),
            _ => string.Format(
                CultureInfo.InvariantCulture,
                "[MISSING-SYM] {0} -> {1}!{2} (ibnRva=0x{3:X}, iatRva=0x{4:X})",
                ImagePath,
                ModuleName,
                SymbolName,
                ImportByNameRva,
                IatRva),
        };
    }
}
