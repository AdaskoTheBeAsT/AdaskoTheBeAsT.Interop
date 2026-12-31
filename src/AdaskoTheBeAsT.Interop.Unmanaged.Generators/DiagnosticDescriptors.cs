using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal static class DiagnosticDescriptors
{
    public const string Category = "AdaskoTheBeAsT.Interop.Unmanaged";

    public static readonly DiagnosticDescriptor UnsupportedRawAbiType = new(
        id: "ATI0001",
        title: "Unsupported raw ABI type",
        messageFormat: "Native export '{0}' uses unsupported raw ABI type '{1}'. Declare a verified native-width primitive, pointer, enum, or unmanaged struct.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Raw native API bindings support only fixed-width integer and floating-point primitives (excluding bool and char), nint, nuint, unmanaged pointers, unmanaged function pointers, enums, and verified unmanaged structs.");

    public static readonly DiagnosticDescriptor MissingCallingConvention = new(
        id: "ATI0002",
        title: "Missing effective calling convention",
        messageFormat: "Native export '{0}' does not specify a supported explicit calling convention ({1}). Declare CallingConvention.Cdecl or CallingConvention.StdCall on [NativeApi] or [NativeExport].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Every generated native export must resolve to an explicit CallingConvention.Cdecl or CallingConvention.StdCall.");

    public static readonly DiagnosticDescriptor ImplicitBooleanRepresentation = new(
        id: "ATI0003",
        title: "Implicit Boolean representation",
        messageFormat: "Native export '{0}' uses System.Boolean ('{1}'), which has no single native ABI width. Match the native header's exact integer width (such as byte or int).",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "C and Win32 headers represent booleans with different widths (1-byte _Bool vs 4-byte BOOL). Declare the exact integer width explicitly.");

    public static readonly DiagnosticDescriptor NestedManagedFieldInRawStruct = new(
        id: "ATI0004",
        title: "Nested managed field in raw struct",
        messageFormat: "Native export '{0}' uses struct '{1}' containing managed reference field '{2}' of type '{3}'. Define an unmanaged representation.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Structs crossing a raw native ABI boundary must not contain managed object references.");

    public static readonly DiagnosticDescriptor UnsupportedNativeLayout = new(
        id: "ATI0005",
        title: "Unsupported or automatic native layout",
        messageFormat: "Native export '{0}' uses struct '{1}' with unsupported or automatic native layout ({2}). Verify packing and offsets and declare a non-empty [StructLayout(LayoutKind.Sequential)] or [StructLayout(LayoutKind.Explicit)] struct.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Structs crossing a raw native ABI boundary must be non-generic, non-empty, non-ref structs with explicit Sequential or Explicit layout.");

    public static readonly DiagnosticDescriptor ConflictingExportAbi = new(
        id: "ATI0012",
        title: "Same export with conflicting ABI declarations",
        messageFormat: "Native export '{0}' is declared multiple times in '{1}' with conflicting ABI signatures ('{2}' vs '{3}'). Reconcile the signatures or split platform tables.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Multiple declarations referencing the same native export symbol within an API type must agree on calling convention, return type, and parameter types.");

    public static readonly DiagnosticDescriptor AutomaticMarshallingNotSupported = new(
        id: "ATI0015",
        title: "Raw binding requests automatic marshalling",
        messageFormat: "Native export '{0}' requests automatic marshalling ({1}). Raw native bindings do not perform automatic marshalling; use explicit native-width types or buffers.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Raw native API bindings reject [MarshalAs], [In]/[Out] marshalling modifiers, strings, StringBuilder, arrays, delegates, and SafeHandle parameters.");

    public static readonly DiagnosticDescriptor InvalidNativeApiDeclaration = new(
        id: "ATI0016",
        title: "Invalid NativeApi type declaration",
        messageFormat: "Type '{0}' marked with [NativeApi] is invalid: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[NativeApi] requires a top-level, non-generic, non-file sealed partial class.");

    public static readonly DiagnosticDescriptor InvalidNativeExportDeclaration = new(
        id: "ATI0017",
        title: "Invalid NativeExport method declaration",
        messageFormat: "Method '{0}' marked with [NativeExport] is invalid: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[NativeExport] requires a non-static, non-generic defining partial method inside a [NativeApi] class with a non-empty export name containing no NUL characters.");

    public static readonly DiagnosticDescriptor GeneratedMemberCollision = new(
        id: "ATI0018",
        title: "Generated member name collision",
        messageFormat: "Generated member '{0}' for native export '{1}' collides with an existing or duplicate member in '{2}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Generated capability properties such as Has<Method> must not collide with user-declared members or overloaded optional export methods.");

    public static readonly DiagnosticDescriptor UnsafeCodeRequired = new(
        id: "ATI0019",
        title: "Unsafe code required for generated native API bindings",
        messageFormat: "Type '{0}' requires <AllowUnsafeBlocks>true</AllowUnsafeBlocks> to emit cached unmanaged function pointer bindings",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Unmanaged function pointer bindings require compiling with unsafe blocks enabled.");
}
