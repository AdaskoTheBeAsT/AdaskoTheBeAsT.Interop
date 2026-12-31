namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record NativeApiModel(
    string HintName,
    string Namespace,
    string TypeName,
    string EscapedTypeName,
    string Accessibility,
    bool HasCollidingConstructor,
    bool CanEmit,
    LocationInfo TypeLocation,
    EquatableArray<NativeExportModel> Exports,
    EquatableArray<DiagnosticInfo> Diagnostics);
