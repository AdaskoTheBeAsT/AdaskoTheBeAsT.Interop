namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Classifies why a static PE import could not be resolved on the current Windows host.
/// </summary>
public enum PeUnresolvedImportKind
{
    /// <summary>
    /// The imported DLL itself could not be located or loaded.
    /// </summary>
    MissingModule = 0,

    /// <summary>
    /// The imported DLL loaded, but the requested ASCII symbol name was not exported.
    /// </summary>
    MissingSymbol = 1,

    /// <summary>
    /// The imported DLL loaded, but the requested 16-bit ordinal was not exported.
    /// </summary>
    MissingOrdinal = 2,
}
