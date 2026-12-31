namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record NativeApiDefaults(
    NativeCallingConventionKind CallingConvention,
    string InvalidConventionLabel,
    bool SetLastError);
