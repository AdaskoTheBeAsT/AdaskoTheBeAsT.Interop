using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    LocationInfo Location,
    EquatableArray<string> MessageArgs)
{
    public Diagnostic CreateDiagnostic()
    {
        var args = new object[MessageArgs.Length];
        for (var i = 0; i < MessageArgs.Length; i++)
        {
            args[i] = MessageArgs[i];
        }

        return Diagnostic.Create(Descriptor, Location.ToLocation(), args);
    }
}
