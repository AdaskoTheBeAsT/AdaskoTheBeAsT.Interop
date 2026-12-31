namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record NativeParameterModel(
    string Name,
    string EscapedName,
    string TypeName,
    string CanonicalTypeName,
    bool RequiresUnsafe,
    NativeParameterRefKind RefKind,
    NativeStringMarshalKind StringMarshalKind,
    bool StringMarshalStrict);
