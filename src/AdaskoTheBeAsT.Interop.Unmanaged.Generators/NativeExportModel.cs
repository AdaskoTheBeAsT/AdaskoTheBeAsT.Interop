namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record NativeExportModel(
    string MethodName,
    string EscapedMethodName,
    string Accessibility,
    string ExportName,
    EquatableArray<string> AlternateNames,
    bool Optional,
    bool SetLastError,
    NativeCallingConventionKind CallingConvention,
    string ReturnTypeName,
    string CanonicalReturnTypeName,
    bool ReturnsVoid,
    bool RequiresUnsafeSignature,
    EquatableArray<NativeParameterModel> Parameters,
    string CanonicalAbiKey);
