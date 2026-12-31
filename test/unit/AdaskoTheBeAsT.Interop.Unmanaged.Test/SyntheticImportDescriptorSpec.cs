using System.Collections.Generic;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class SyntheticImportDescriptorSpec
{
    public SyntheticImportDescriptorSpec(
        string moduleName,
        IReadOnlyList<(ushort Hint, string? Name, ushort Ordinal)> thunks)
    {
        ModuleName = moduleName;
        Thunks = thunks;
    }

    public string ModuleName { get; }

    public IReadOnlyList<(ushort Hint, string? Name, ushort Ordinal)> Thunks { get; }
}
