using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

// Serializes tests that load unrenamed iso* fixture DLLs against tests querying the process-global Win32 module table.
[CollectionDefinition(Name, DisableParallelization = true)]
public static class NativeModuleTableTestCollection
{
    public const string Name = "NativeModuleTable";
}
