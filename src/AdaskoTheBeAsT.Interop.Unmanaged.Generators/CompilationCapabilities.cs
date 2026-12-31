namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record CompilationCapabilities(
    bool AllowUnsafe,
    bool SupportsFunctionPointers,
    bool SupportsLastSystemError,
    bool SupportsNativeUtf8Scope,
    bool SupportsNativeAnsiScope);
