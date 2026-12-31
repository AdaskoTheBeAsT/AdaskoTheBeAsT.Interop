using System.Collections.Generic;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class SyntheticImportDescriptorSpec(
    string moduleName,
    IReadOnlyList<(ushort Hint, string? Name, ushort Ordinal)> thunks)
{
    public string ModuleName { get; } = moduleName;

    public IReadOnlyList<(ushort Hint, string? Name, ushort Ordinal)> Thunks { get; } = thunks;
}
