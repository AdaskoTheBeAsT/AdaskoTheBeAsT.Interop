using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal static class RawAbiTypeValidator
{
    public const string NativeUtf8AttributeName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeUtf8Attribute";
    public const string NativeUtf16AttributeName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeUtf16Attribute";
    public const string NativeAnsiAttributeName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeAnsiAttribute";

    private const string CLongMetadataName = "System.Runtime.InteropServices.CLong";
    private const string CULongMetadataName = "System.Runtime.InteropServices.CULong";
    private const string MarshalAsAttributeName = "System.Runtime.InteropServices.MarshalAsAttribute";
    private const string InAttributeName = "System.Runtime.InteropServices.InAttribute";
    private const string OutAttributeName = "System.Runtime.InteropServices.OutAttribute";
    private const string MarshalUsingAttributeName = "System.Runtime.InteropServices.Marshalling.MarshalUsingAttribute";
    private const string DllImportAttributeName = "System.Runtime.InteropServices.DllImportAttribute";
    private const string LibraryImportAttributeName = "System.Runtime.InteropServices.LibraryImportAttribute";
    private const string PreserveSigAttributeName = "System.Runtime.InteropServices.PreserveSigAttribute";
    private const string StructLayoutAttributeName = "System.Runtime.InteropServices.StructLayoutAttribute";
    private const string CallConvCdeclName = "System.Runtime.CompilerServices.CallConvCdecl";
    private const string CallConvStdcallName = "System.Runtime.CompilerServices.CallConvStdcall";

    private const SymbolDisplayMiscellaneousOptions DeclarationMiscOptions =
        SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
        | SymbolDisplayMiscellaneousOptions.UseSpecialTypes;

    private static readonly SymbolDisplayFormat FullyQualifiedTypeFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: DeclarationMiscOptions);

    private static readonly SymbolDisplayFormat CanonicalTypeFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.None);

    private static readonly HashSet<string> DisallowedBclMetadataStructs =
    [
        with(StringComparer.Ordinal),
        "System.DateTime",
        "System.DateTimeOffset",
        "System.TimeSpan",
        "System.DateOnly",
        "System.TimeOnly",
        "System.Index",
        "System.Range",
        "System.ValueTuple",
        "System.Half",
        "System.Int128",
        "System.UInt128",
        "System.TypedReference",
        "System.RuntimeArgumentHandle",
        "System.ArgIterator",
    ];

    public static bool ValidateMethod(
        Compilation compilation,
        IMethodSymbol method,
        string exportDisplayName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics)
    {
        var isValid = ValidateMethodAttributesAndVararg(method, exportDisplayName, methodLocation, diagnostics);
        if (!ValidateReturnType(compilation, method, exportDisplayName, methodLocation, diagnostics))
        {
            isValid = false;
        }

        foreach (var parameter in method.Parameters.Where(p => !ValidateParameter(compilation, method, p, exportDisplayName, methodLocation, diagnostics)))
        {
            isValid = false;
        }

        return isValid;
    }

    public static string FormatTypeForDeclaration(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Void)
        {
            return "void";
        }

        if (type.IsNativeIntegerType)
        {
            return type.SpecialType == SpecialType.System_IntPtr ? "nint" : "nuint";
        }

        if (type.SpecialType == SpecialType.System_IntPtr)
        {
            return "global::System.IntPtr";
        }

        if (type.SpecialType == SpecialType.System_UIntPtr)
        {
            return "global::System.UIntPtr";
        }

        if (type is IPointerTypeSymbol pointerType)
        {
            return FormatTypeForDeclaration(pointerType.PointedAtType) + "*";
        }

        if (type is IFunctionPointerTypeSymbol functionPointer)
        {
            return FormatFunctionPointerForDeclaration(functionPointer);
        }

        return type.ToDisplayString(FullyQualifiedTypeFormat);
    }

    public static string FormatCanonicalType(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Void)
        {
            return "System.Void";
        }

        if (type.SpecialType == SpecialType.System_IntPtr)
        {
            return "System.IntPtr";
        }

        if (type.SpecialType == SpecialType.System_UIntPtr)
        {
            return "System.UIntPtr";
        }

        if (type is IPointerTypeSymbol pointerType)
        {
            return FormatCanonicalType(pointerType.PointedAtType) + "*";
        }

        if (type is IFunctionPointerTypeSymbol functionPointer)
        {
            return FormatCanonicalFunctionPointer(functionPointer);
        }

        return type.ToDisplayString(CanonicalTypeFormat);
    }

    public static bool TypeRequiresUnsafe(ITypeSymbol type)
    {
        return type is IPointerTypeSymbol or IFunctionPointerTypeSymbol;
    }

    public static bool TryGetNativeStringAttribute(
        ImmutableArray<AttributeData> attributes,
        out NativeStringMarshalKind kind,
        out bool strict,
        out bool hasConflict)
    {
        kind = NativeStringMarshalKind.None;
        strict = true;
        hasConflict = false;

        var utf8 = FindAttribute(attributes, NativeUtf8AttributeName);
        var utf16 = FindAttribute(attributes, NativeUtf16AttributeName);
        var ansi = FindAttribute(attributes, NativeAnsiAttributeName);

        var count = (utf8 is not null ? 1 : 0)
                    + (utf16 is not null ? 1 : 0)
                    + (ansi is not null ? 1 : 0);
        if (count == 0)
        {
            return false;
        }

        if (count > 1)
        {
            hasConflict = true;
            return true;
        }

        if (utf8 is not null)
        {
            kind = NativeStringMarshalKind.Utf8;
            return true;
        }

        if (utf16 is not null)
        {
            kind = NativeStringMarshalKind.Utf16;
            return true;
        }

        kind = NativeStringMarshalKind.Ansi;
        strict = ExtractAnsiStrictFlag(ansi!);
        return true;
    }

    public static string EscapeIdentifier(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return identifier;
        }

        return SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None
            ? "@" + identifier
            : identifier;
    }

    private static bool ValidateMethodAttributesAndVararg(
        IMethodSymbol method,
        string exportDisplayName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        var disallowedMethodAttribute = FindDisallowedMethodAttribute(method.GetAttributes());
        if (disallowedMethodAttribute is not null)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.AutomaticMarshallingNotSupported,
                methodLocation,
                exportDisplayName,
                disallowedMethodAttribute));
            isValid = false;
        }

        if (method.IsVararg)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedRawAbiType,
                methodLocation,
                exportDisplayName,
                "__arglist"));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateReturnType(
        Compilation compilation,
        IMethodSymbol method,
        string exportDisplayName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics)
    {
        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedRawAbiType,
                methodLocation,
                exportDisplayName,
                "ref " + method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            return false;
        }

        var returnMarshallingAttribute = FindMarshallingAttribute(method.GetReturnTypeAttributes());
        if (returnMarshallingAttribute is not null)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.AutomaticMarshallingNotSupported,
                methodLocation,
                exportDisplayName,
                "return: " + returnMarshallingAttribute));
            return false;
        }

        if (method.ReturnType.SpecialType == SpecialType.System_Void
            || IsPlatformLongType(method.ReturnType))
        {
            return true;
        }

        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        return ValidateType(compilation, method.ReturnType, exportDisplayName, methodLocation, diagnostics, visited);
    }

    private static bool ValidateParameter(
        Compilation compilation,
        IMethodSymbol method,
        IParameterSymbol parameter,
        string exportDisplayName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics)
    {
        var paramLocation = GetPrimaryLocation(parameter, methodLocation);
        var paramAttributes = parameter.GetAttributes();
        var paramMarshallingAttribute = FindMarshallingAttribute(paramAttributes);
        if (paramMarshallingAttribute is not null)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.AutomaticMarshallingNotSupported,
                paramLocation,
                exportDisplayName,
                paramMarshallingAttribute + " on parameter '" + parameter.Name + "'"));
            return false;
        }

        if (TryGetNativeStringAttribute(paramAttributes, out var stringKind, out _, out var hasConflict))
        {
            return ValidateNativeStringParameter(method, parameter, stringKind, hasConflict, paramLocation, diagnostics);
        }

        if (parameter.RefKind is not (RefKind.None
            or RefKind.Ref
            or RefKind.Out
            or RefKind.In
            or RefKind.RefReadOnlyParameter))
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedRawAbiType,
                paramLocation,
                exportDisplayName,
                FormatRefKind(parameter.RefKind) + " " + parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            return false;
        }

        if (parameter.RefKind == RefKind.None && IsPlatformLongType(parameter.Type))
        {
            return true;
        }

        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        return ValidateType(compilation, parameter.Type, exportDisplayName, paramLocation, diagnostics, visited);
    }

    private static string FormatFunctionPointerForDeclaration(IFunctionPointerTypeSymbol functionPointer)
    {
        var signature = functionPointer.Signature;
        var conv = GetFunctionPointerCallingConventionToken(signature);
        var parts = new List<string>(signature.Parameters.Length + 1);
        for (var i = 0; i < signature.Parameters.Length; i++)
        {
            parts.Add(FormatTypeForDeclaration(signature.Parameters[i].Type));
        }

        parts.Add(FormatTypeForDeclaration(signature.ReturnType));
        return "delegate* unmanaged[" + conv + "]<" + string.Join(", ", parts) + ">";
    }

    private static string FormatCanonicalFunctionPointer(IFunctionPointerTypeSymbol functionPointer)
    {
        var signature = functionPointer.Signature;
        var conv = GetFunctionPointerCallingConventionToken(signature);
        var parts = new List<string>(signature.Parameters.Length + 1);
        for (var i = 0; i < signature.Parameters.Length; i++)
        {
            parts.Add(FormatCanonicalType(signature.Parameters[i].Type));
        }

        parts.Add(FormatCanonicalType(signature.ReturnType));
        return "delegate* unmanaged[" + conv + "]<" + string.Join(", ", parts) + ">";
    }

    private static string GetFunctionPointerCallingConventionToken(IMethodSymbol signature)
    {
        if (signature.CallingConvention == SignatureCallingConvention.CDecl)
        {
            return "Cdecl";
        }

        if (signature.CallingConvention == SignatureCallingConvention.StdCall)
        {
            return "Stdcall";
        }

        foreach (var convType in signature.UnmanagedCallingConventionTypes)
        {
            var name = convType.ToDisplayString(CanonicalTypeFormat);
            if (string.Equals(name, CallConvCdeclName, StringComparison.Ordinal))
            {
                return "Cdecl";
            }

            if (string.Equals(name, CallConvStdcallName, StringComparison.Ordinal))
            {
                return "Stdcall";
            }
        }

        return "Cdecl";
    }

    private static bool ValidateType(
        Compilation compilation,
        ITypeSymbol type,
        string exportDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visited)
    {
        if (type.TypeKind == TypeKind.Error)
        {
            return false;
        }

        if (IsAutomaticMarshallingType(type, out var marshallingReason))
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.AutomaticMarshallingNotSupported,
                location,
                exportDisplayName,
                marshallingReason));
            return false;
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.ImplicitBooleanRepresentation,
                location,
                exportDisplayName,
                type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            return false;
        }

        if (type is IPointerTypeSymbol pointerType)
        {
            return pointerType.PointedAtType.SpecialType == SpecialType.System_Void
                   || ValidateType(compilation, pointerType.PointedAtType, exportDisplayName, location, diagnostics, visited);
        }

        if (type is IFunctionPointerTypeSymbol functionPointer)
        {
            return ValidateFunctionPointerType(compilation, functionPointer, exportDisplayName, location, diagnostics, visited);
        }

        if (IsSupportedPrimitive(type.SpecialType))
        {
            return true;
        }

        return ValidateComplexValueOrReject(compilation, type, exportDisplayName, location, diagnostics, visited);
    }

    private static bool ValidateComplexValueOrReject(
        Compilation compilation,
        ITypeSymbol type,
        string exportDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visited)
    {
        if (type.TypeKind == TypeKind.Enum)
        {
            return type is INamedTypeSymbol enumType
                   && enumType.EnumUnderlyingType is not null
                   && IsSupportedPrimitive(enumType.EnumUnderlyingType.SpecialType);
        }

        if (type is INamedTypeSymbol namedType && namedType.TypeKind == TypeKind.Struct)
        {
            if (IsDisallowedValueType(namedType))
            {
                diagnostics.Add(CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedRawAbiType,
                    location,
                    exportDisplayName,
                    namedType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                return false;
            }

            return ValidateStructType(compilation, namedType, exportDisplayName, location, diagnostics, visited);
        }

        diagnostics.Add(CreateDiagnostic(
            DiagnosticDescriptors.UnsupportedRawAbiType,
            location,
            exportDisplayName,
            type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        return false;
    }

    private static bool ValidateFunctionPointerType(
        Compilation compilation,
        IFunctionPointerTypeSymbol functionPointer,
        string exportDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visited)
    {
        var signature = functionPointer.Signature;
        if (!IsSupportedFunctionPointerConvention(signature)
            || signature.ReturnsByRef
            || signature.ReturnsByRefReadonly)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedRawAbiType,
                location,
                exportDisplayName,
                functionPointer.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            return false;
        }

        if (signature.ReturnType.SpecialType != SpecialType.System_Void
            && !IsPlatformLongType(signature.ReturnType)
            && !ValidateType(compilation, signature.ReturnType, exportDisplayName, location, diagnostics, visited))
        {
            return false;
        }

        foreach (var parameter in signature.Parameters)
        {
            if (parameter.RefKind != RefKind.None)
            {
                diagnostics.Add(CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedRawAbiType,
                    location,
                    exportDisplayName,
                    functionPointer.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                return false;
            }

            if (!IsPlatformLongType(parameter.Type)
                && !ValidateType(compilation, parameter.Type, exportDisplayName, location, diagnostics, visited))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSupportedFunctionPointerConvention(IMethodSymbol signature)
    {
        if (signature.CallingConvention is SignatureCallingConvention.CDecl or SignatureCallingConvention.StdCall)
        {
            return true;
        }

        if (signature.CallingConvention != SignatureCallingConvention.Unmanaged
            || signature.UnmanagedCallingConventionTypes.Length != 1)
        {
            return false;
        }

        var convName = signature.UnmanagedCallingConventionTypes[0].ToDisplayString(CanonicalTypeFormat);
        return string.Equals(convName, CallConvCdeclName, StringComparison.Ordinal)
               || string.Equals(convName, CallConvStdcallName, StringComparison.Ordinal);
    }

    private static bool ValidateStructType(
        Compilation compilation,
        INamedTypeSymbol structType,
        string exportDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(structType))
        {
            return true;
        }

        var structDisplayName = structType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        if (!ValidateStructShapeAndLayout(compilation, structType, exportDisplayName, structDisplayName, location, diagnostics))
        {
            return false;
        }

        var fields = structType.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(static field => !field.IsStatic && !field.IsConst)
            .ToList();

        if (fields.Count == 0)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                "empty struct"));
            return false;
        }

        return ValidateStructFields(compilation, fields, exportDisplayName, structDisplayName, location, diagnostics, visited);
    }

    private static bool ValidateStructShapeAndLayout(
        Compilation compilation,
        INamedTypeSymbol structType,
        string exportDisplayName,
        string structDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics)
    {
        if (structType.IsRefLikeType)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                "ref struct"));
            return false;
        }

        if (structType.IsGenericType)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                "generic struct uses automatic CLR layout"));
            return false;
        }

        return ValidateStructLayoutAttribute(compilation, structType, exportDisplayName, structDisplayName, location, diagnostics);
    }

    private static bool ValidateStructFields(
        Compilation compilation,
        List<IFieldSymbol> fields,
        string exportDisplayName,
        string structDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visited)
    {
        foreach (var field in fields)
        {
            var fieldMarshalling = FindMarshallingAttribute(field.GetAttributes());
            if (fieldMarshalling is not null)
            {
                diagnostics.Add(CreateDiagnostic(
                    DiagnosticDescriptors.AutomaticMarshallingNotSupported,
                    location,
                    exportDisplayName,
                    fieldMarshalling + " on field '" + structDisplayName + "." + field.Name + "'"));
                return false;
            }

            if (field.Type.IsReferenceType)
            {
                diagnostics.Add(CreateDiagnostic(
                    DiagnosticDescriptors.NestedManagedFieldInRawStruct,
                    location,
                    exportDisplayName,
                    structDisplayName,
                    field.Name,
                    field.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                return false;
            }

            if (!ValidateType(compilation, field.Type, exportDisplayName, location, diagnostics, visited))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidateStructLayoutAttribute(
        Compilation compilation,
        INamedTypeSymbol structType,
        string exportDisplayName,
        string structDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics)
    {
        var layoutAttribute = FindAttribute(structType.GetAttributes(), StructLayoutAttributeName);
        if (layoutAttribute is not null)
        {
            var layoutKind = ExtractLayoutKind(layoutAttribute);
            if (layoutKind is 0 or 2)
            {
                return true;
            }

            var reason = layoutKind == 3 ? "LayoutKind.Auto" : "unsupported LayoutKind";
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                reason));
            return false;
        }

        var isInSource = structType.Locations.Any(static loc => loc.IsInSource);
        if (isInSource)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                "missing explicit [StructLayout(LayoutKind.Sequential)] or [StructLayout(LayoutKind.Explicit)]"));
            return false;
        }

        return ValidateMetadataStructLayout(compilation, structType, exportDisplayName, structDisplayName, location, diagnostics);
    }

    private static bool ValidateMetadataStructLayout(
        Compilation compilation,
        INamedTypeSymbol structType,
        string exportDisplayName,
        string structDisplayName,
        LocationInfo location,
        List<DiagnosticInfo> diagnostics)
    {
        var canonicalName = structType.ToDisplayString(CanonicalTypeFormat);
        if (DisallowedBclMetadataStructs.Contains(canonicalName))
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                "non-ABI or automatic runtime layout"));
            return false;
        }

        if (MetadataStructLayoutInspector.TryGetLayoutKind(compilation, structType, out var metadataLayout))
        {
            if (metadataLayout is System.Runtime.InteropServices.LayoutKind.Sequential
                or System.Runtime.InteropServices.LayoutKind.Explicit)
            {
                return true;
            }

            var reason = metadataLayout == System.Runtime.InteropServices.LayoutKind.Auto
                ? "LayoutKind.Auto"
                : "unsupported LayoutKind";
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedNativeLayout,
                location,
                exportDisplayName,
                structDisplayName,
                reason));
            return false;
        }

        diagnostics.Add(CreateDiagnostic(
            DiagnosticDescriptors.UnsupportedNativeLayout,
            location,
            exportDisplayName,
            structDisplayName,
            "unable to verify explicit sequential or explicit native layout"));
        return false;
    }

    private static int ExtractLayoutKind(AttributeData layoutAttribute)
    {
        if (layoutAttribute.ConstructorArguments.Length == 0)
        {
            return -1;
        }

        var argValue = layoutAttribute.ConstructorArguments[0].Value;
        return argValue switch
        {
            int intValue => intValue,
            short shortValue => shortValue,
            _ => -1,
        };
    }

    private static bool IsSupportedPrimitive(SpecialType specialType)
    {
        return specialType is SpecialType.System_SByte
            or SpecialType.System_Byte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64
            or SpecialType.System_Single
            or SpecialType.System_Double
            or SpecialType.System_IntPtr
            or SpecialType.System_UIntPtr;
    }

    private static bool IsDisallowedValueType(INamedTypeSymbol namedType)
    {
        if (namedType.SpecialType is SpecialType.System_Decimal or SpecialType.System_Char)
        {
            return true;
        }

        if (IsPlatformLongType(namedType))
        {
            return true;
        }

        if (namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return true;
        }

        var originalName = namedType.OriginalDefinition.ToDisplayString(CanonicalTypeFormat);
        return string.Equals(originalName, "System.Span<T>", StringComparison.Ordinal)
               || string.Equals(originalName, "System.ReadOnlySpan<T>", StringComparison.Ordinal);
    }

    private static bool IsPlatformLongType(ITypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Struct)
        {
            return false;
        }

        var canonicalName = type.ToDisplayString(CanonicalTypeFormat);
        return string.Equals(canonicalName, CLongMetadataName, StringComparison.Ordinal)
               || string.Equals(canonicalName, CULongMetadataName, StringComparison.Ordinal);
    }

    private static bool ExtractAnsiStrictFlag(AttributeData ansiAttribute)
    {
        foreach (var named in ansiAttribute.NamedArguments)
        {
            if (string.Equals(named.Key, "Strict", StringComparison.Ordinal)
                && named.Value.Value is bool flag)
            {
                return flag;
            }
        }

        return true;
    }

    private static bool ValidateNativeStringParameter(
        IMethodSymbol method,
        IParameterSymbol parameter,
        NativeStringMarshalKind stringKind,
        bool hasConflict,
        LocationInfo paramLocation,
        List<DiagnosticInfo> diagnostics)
    {
        if (hasConflict)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.InvalidNativeExportDeclaration,
                paramLocation,
                method.Name,
                "parameter '" + parameter.Name + "' cannot combine multiple native string marshaling attributes ([NativeUtf8], [NativeUtf16], [NativeAnsi])."));
            return false;
        }

        if (parameter.RefKind != RefKind.None || parameter.Type.SpecialType != SpecialType.System_String)
        {
            var attrLabel = FormatNativeStringAttributeLabel(stringKind);
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.InvalidNativeExportDeclaration,
                paramLocation,
                method.Name,
                attrLabel + " on parameter '" + parameter.Name + "' can only be applied to by-value string parameters."));
            return false;
        }

        return true;
    }

    private static string FormatNativeStringAttributeLabel(NativeStringMarshalKind kind)
    {
        return kind switch
        {
            NativeStringMarshalKind.Utf8 => "[NativeUtf8]",
            NativeStringMarshalKind.Utf16 => "[NativeUtf16]",
            NativeStringMarshalKind.Ansi => "[NativeAnsi]",
            _ => "[NativeUtf8]",
        };
    }

    private static bool IsAutomaticMarshallingType(
        ITypeSymbol type,
        out string reason)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            reason = "type 'string'";
            return true;
        }

        if (type is IArrayTypeSymbol)
        {
            reason = "array type '" + type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + "'";
            return true;
        }

        if (type.TypeKind == TypeKind.Delegate)
        {
            reason = "delegate type '" + type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + "'";
            return true;
        }

        if (InheritsFromOrEquals(type, "System.Text.StringBuilder"))
        {
            reason = "type 'System.Text.StringBuilder'";
            return true;
        }

        if (InheritsFromOrEquals(type, "System.Runtime.InteropServices.SafeHandle"))
        {
            reason = "SafeHandle type '" + type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + "'";
            return true;
        }

        if (InheritsFromOrEquals(type, "System.Runtime.InteropServices.CriticalHandle"))
        {
            reason = "CriticalHandle type '" + type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + "'";
            return true;
        }

        if (InheritsFromOrEquals(type, "System.Runtime.InteropServices.HandleRef"))
        {
            reason = "type 'System.Runtime.InteropServices.HandleRef'";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    private static bool InheritsFromOrEquals(
        ITypeSymbol type,
        string fullMetadataName)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (string.Equals(current.ToDisplayString(CanonicalTypeFormat), fullMetadataName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string? FindDisallowedMethodAttribute(ImmutableArray<AttributeData> attributes)
    {
        foreach (var attribute in attributes)
        {
            var name = attribute.AttributeClass?.ToDisplayString(CanonicalTypeFormat);
            if (string.Equals(name, DllImportAttributeName, StringComparison.Ordinal))
            {
                return "[DllImport]";
            }

            if (string.Equals(name, LibraryImportAttributeName, StringComparison.Ordinal))
            {
                return "[LibraryImport]";
            }

            if (string.Equals(name, PreserveSigAttributeName, StringComparison.Ordinal))
            {
                return "[PreserveSig]";
            }
        }

        return null;
    }

    private static string? FindMarshallingAttribute(ImmutableArray<AttributeData> attributes)
    {
        foreach (var attribute in attributes)
        {
            var name = attribute.AttributeClass?.ToDisplayString(CanonicalTypeFormat);
            if (string.Equals(name, MarshalAsAttributeName, StringComparison.Ordinal))
            {
                return "[MarshalAs]";
            }

            if (string.Equals(name, InAttributeName, StringComparison.Ordinal))
            {
                return "[In]";
            }

            if (string.Equals(name, OutAttributeName, StringComparison.Ordinal))
            {
                return "[Out]";
            }

            if (string.Equals(name, MarshalUsingAttributeName, StringComparison.Ordinal))
            {
                return "[MarshalUsing]";
            }
        }

        return null;
    }

    private static AttributeData? FindAttribute(
        ImmutableArray<AttributeData> attributes,
        string fullMetadataName)
    {
        foreach (var attribute in attributes)
        {
            var name = attribute.AttributeClass?.ToDisplayString(CanonicalTypeFormat);
            if (string.Equals(name, fullMetadataName, StringComparison.Ordinal))
            {
                return attribute;
            }
        }

        return null;
    }

    private static LocationInfo GetPrimaryLocation(
        ISymbol symbol,
        LocationInfo fallback)
    {
        foreach (var location in symbol.Locations)
        {
            if (location.IsInSource)
            {
                return LocationInfo.FromLocation(location);
            }
        }

        return fallback;
    }

    private static string FormatRefKind(RefKind refKind)
    {
        return refKind switch
        {
            RefKind.Ref => "ref",
            RefKind.Out => "out",
            RefKind.In => "in",
            RefKind.RefReadOnlyParameter => "ref readonly",
            _ => "byref",
        };
    }

    private static DiagnosticInfo CreateDiagnostic(
        DiagnosticDescriptor descriptor,
        LocationInfo location,
        params string[] args)
    {
        return new DiagnosticInfo(
            descriptor,
            location,
            new EquatableArray<string>(ImmutableArray.CreateRange(args)));
    }
}
