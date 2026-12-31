namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Immutable description of a single ordinary or delay-load import thunk extracted from a PE32 or PE32+ image.
/// </summary>
public sealed class PeImportedSymbol
{
    internal PeImportedSymbol()
    {
    }

    /// <summary>
    /// Gets the imported module name as recorded in the PE descriptor.
    /// </summary>
    public string ModuleName { get; internal init; } = string.Empty;

    /// <summary>
    /// Gets the imported ASCII symbol name, or <see langword="null"/> when <see cref="IsOrdinal"/> is <see langword="true"/>.
    /// </summary>
    public string? SymbolName { get; internal init; }

    /// <summary>
    /// Gets the 16-bit import ordinal, or <see langword="null"/> for a named import.
    /// </summary>
    public ushort? Ordinal { get; internal init; }

    /// <summary>
    /// Gets the <c>IMAGE_IMPORT_BY_NAME.Hint</c> value for named imports, or <c>0</c> for ordinal imports.
    /// </summary>
    public ushort Hint { get; internal init; }

    /// <summary>
    /// Gets the RVA of the <c>IMAGE_IMPORT_BY_NAME</c> structure for named imports, or <c>0</c> for ordinal imports.
    /// </summary>
    public uint ImportByNameRva { get; internal init; }

    /// <summary>
    /// Gets the RVA of the corresponding IAT thunk slot, or <c>0</c> when the descriptor does not carry a FirstThunk RVA.
    /// </summary>
    public uint IatRva { get; internal init; }

    /// <summary>
    /// Gets the zero-based index of the owning descriptor in the ordinary or delay-load import table.
    /// </summary>
    public int DescriptorIndex { get; internal init; }

    /// <summary>
    /// Gets a value indicating whether this thunk imports by ordinal rather than by symbol name.
    /// </summary>
    public bool IsOrdinal => Ordinal.HasValue;

    /// <summary>
    /// Gets a value indicating whether this thunk belongs to <c>IMAGE_DIRECTORY_ENTRY_DELAY_IMPORT</c> rather than the ordinary import directory.
    /// </summary>
    public bool IsDelayImport { get; internal init; }
}
