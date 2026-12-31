using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal static class NativeApiModelExtractor
{
    public const string NativeApiAttributeMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeApiAttribute";
    public const string NativeExportAttributeMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeExportAttribute";
    private const string UnmanagedLibraryMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.UnmanagedLibrary";

    private static readonly SymbolDisplayFormat NamespaceFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    private static readonly SymbolDisplayFormat CanonicalMetadataFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.None);

    public static NativeApiModel? Extract(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol
            || context.TargetNode is not ClassDeclarationSyntax classDeclaration
            || !IsPrimaryAttributedDeclaration(typeSymbol, classDeclaration))
        {
            return null;
        }

        var typeLocation = LocationInfo.FromLocation(classDeclaration.Identifier.GetLocation());
        var namespaceName = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString(NamespaceFormat);
        var rawNamespaceName = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString(CanonicalMetadataFormat);
        var typeName = typeSymbol.Name;
        var escapedTypeName = RawAbiTypeValidator.EscapeIdentifier(typeName);
        var hintName = BuildHintName(rawNamespaceName, typeName);
        var typeAccessibility = FormatAccessibility(typeSymbol.DeclaredAccessibility);

        var diagnostics = new List<DiagnosticInfo>();
        if (!ValidateApiTypeDeclaration(typeSymbol, classDeclaration, typeLocation, diagnostics))
        {
            return CreateInvalidModel(hintName, namespaceName, typeName, escapedTypeName, typeAccessibility, typeLocation, diagnostics);
        }

        var classConvention = ExtractApiCallingConvention(context.Attributes, out var classConventionLabel);
        var classSetLastError = ExtractApiSetLastError(context.Attributes);
        var apiDefaults = new NativeApiDefaults(classConvention, classConventionLabel, classSetLastError);
        var hasCollidingConstructor = HasUnmanagedLibraryConstructor(typeSymbol);
        var exports = ExtractExports(
            context.SemanticModel.Compilation,
            typeSymbol,
            typeLocation,
            apiDefaults,
            diagnostics,
            cancellationToken);

        exports.Sort(CompareExports);
        diagnostics.Sort(CompareDiagnostics);

        return new NativeApiModel(
            hintName,
            namespaceName,
            typeName,
            escapedTypeName,
            typeAccessibility,
            hasCollidingConstructor,
            CanEmit: diagnostics.Count == 0,
            typeLocation,
            new EquatableArray<NativeExportModel>(ImmutableArray.CreateRange(exports)),
            new EquatableArray<DiagnosticInfo>(ImmutableArray.CreateRange(diagnostics)));
    }

    private static List<NativeExportModel> ExtractExports(
        Compilation compilation,
        INamedTypeSymbol typeSymbol,
        LocationInfo typeLocation,
        NativeApiDefaults apiDefaults,
        List<DiagnosticInfo> diagnostics,
        CancellationToken cancellationToken)
    {
        var existingMemberNames = CollectExistingMemberNames(typeSymbol);
        var claimedOptionalProperties = new HashSet<string>(StringComparer.Ordinal);
        var exportAbiMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var exports = new List<NativeExportModel>();

        foreach (var methodSymbol in typeSymbol.GetMembers().OfType<IMethodSymbol>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var exportAttribute = FindAttribute(methodSymbol.GetAttributes(), NativeExportAttributeMetadataName);
            if (exportAttribute is null)
            {
                continue;
            }

            var exportModel = ProcessExportMethod(
                compilation,
                typeSymbol.Name,
                methodSymbol,
                exportAttribute,
                typeLocation,
                apiDefaults,
                existingMemberNames,
                claimedOptionalProperties,
                exportAbiMap,
                diagnostics);
            if (exportModel is not null)
            {
                exports.Add(exportModel);
            }
        }

        return exports;
    }

#pragma warning disable S107 // Internal pipeline coordinator passing per-type extraction tables.
    private static NativeExportModel? ProcessExportMethod(
        Compilation compilation,
        string typeName,
        IMethodSymbol methodSymbol,
        AttributeData exportAttribute,
        LocationInfo typeLocation,
        NativeApiDefaults apiDefaults,
        HashSet<string> existingMemberNames,
        HashSet<string> claimedOptionalProperties,
        Dictionary<string, string> exportAbiMap,
        List<DiagnosticInfo> diagnostics)
#pragma warning restore S107
    {
        var methodLocation = GetMethodLocation(methodSymbol, typeLocation);
        var exportName = ExtractExportName(exportAttribute, methodSymbol.Name);
        var exportDisplayName = !string.IsNullOrWhiteSpace(exportName) ? exportName! : methodSymbol.Name;

        var methodValid = ValidateExportMethodDeclaration(methodSymbol, exportName, methodLocation, diagnostics);
        var alternateNames = ExtractAlternateNames(
            exportAttribute,
            exportName,
            methodSymbol.Name,
            methodLocation,
            diagnostics,
            out var alternateNamesValid);
        if (!alternateNamesValid)
        {
            methodValid = false;
        }

        var effectiveConvention = ValidateExportCallingConvention(
            exportAttribute,
            apiDefaults,
            exportDisplayName,
            methodLocation,
            diagnostics,
            ref methodValid);

        if (!RawAbiTypeValidator.ValidateMethod(compilation, methodSymbol, exportDisplayName, methodLocation, diagnostics))
        {
            methodValid = false;
        }

        var isOptional = ExtractOptionalFlag(exportAttribute);
        if (isOptional && !TryClaimOptionalCapabilityProperty(
                typeName,
                methodSymbol.Name,
                exportDisplayName,
                methodLocation,
                existingMemberNames,
                claimedOptionalProperties,
                diagnostics))
        {
            methodValid = false;
        }

        if (!methodValid || exportName is null)
        {
            return null;
        }

        var exportModel = BuildExportModel(
            methodSymbol,
            exportName,
            alternateNames,
            isOptional,
            ResolveEffectiveSetLastError(exportAttribute, apiDefaults.SetLastError),
            effectiveConvention);
        return TryRegisterExportAbi(exportModel, typeName, methodLocation, exportAbiMap, diagnostics)
            ? exportModel
            : null;
    }

    private static NativeCallingConventionKind ValidateExportCallingConvention(
        AttributeData exportAttribute,
        NativeApiDefaults apiDefaults,
        string exportDisplayName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics,
        ref bool methodValid)
    {
        var effectiveConvention = ResolveEffectiveCallingConvention(
            exportAttribute,
            apiDefaults.CallingConvention,
            apiDefaults.InvalidConventionLabel,
            out var invalidConventionLabel);

        if (effectiveConvention is NativeCallingConventionKind.None or NativeCallingConventionKind.Unsupported)
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.MissingCallingConvention,
                methodLocation,
                exportDisplayName,
                invalidConventionLabel));
            methodValid = false;
        }

        return effectiveConvention;
    }

    private static NativeApiModel CreateInvalidModel(
        string hintName,
        string namespaceName,
        string typeName,
        string escapedTypeName,
        string typeAccessibility,
        LocationInfo typeLocation,
        List<DiagnosticInfo> diagnostics)
    {
        return new NativeApiModel(
            hintName,
            namespaceName,
            typeName,
            escapedTypeName,
            typeAccessibility,
            HasCollidingConstructor: false,
            CanEmit: false,
            typeLocation,
            EquatableArray<NativeExportModel>.Empty,
            new EquatableArray<DiagnosticInfo>(ImmutableArray.CreateRange(diagnostics)));
    }

    private static bool TryRegisterExportAbi(
        NativeExportModel exportModel,
        string typeName,
        LocationInfo methodLocation,
        Dictionary<string, string> exportAbiMap,
        List<DiagnosticInfo> diagnostics)
    {
        if (!TryRegisterSingleExportAbi(exportModel.ExportName, exportModel.CanonicalAbiKey, typeName, methodLocation, exportAbiMap, diagnostics))
        {
            return false;
        }

        for (var i = 0; i < exportModel.AlternateNames.Length; i++)
        {
            if (!TryRegisterSingleExportAbi(exportModel.AlternateNames[i], exportModel.CanonicalAbiKey, typeName, methodLocation, exportAbiMap, diagnostics))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryRegisterSingleExportAbi(
        string symbolName,
        string canonicalAbiKey,
        string typeName,
        LocationInfo methodLocation,
        Dictionary<string, string> exportAbiMap,
        List<DiagnosticInfo> diagnostics)
    {
        if (!exportAbiMap.TryGetValue(symbolName, out var existingAbi))
        {
            exportAbiMap[symbolName] = canonicalAbiKey;
            return true;
        }

        if (string.Equals(existingAbi, canonicalAbiKey, StringComparison.Ordinal))
        {
            return true;
        }

        diagnostics.Add(CreateDiagnostic(
            DiagnosticDescriptors.ConflictingExportAbi,
            methodLocation,
            symbolName,
            typeName,
            existingAbi,
            canonicalAbiKey));
        return false;
    }

    private static bool TryClaimOptionalCapabilityProperty(
        string typeName,
        string methodName,
        string exportDisplayName,
        LocationInfo methodLocation,
        HashSet<string> existingMemberNames,
        HashSet<string> claimedOptionalProperties,
        List<DiagnosticInfo> diagnostics)
    {
        var capabilityPropertyName = "Has" + methodName;
        if (existingMemberNames.Contains(capabilityPropertyName)
            || !claimedOptionalProperties.Add(capabilityPropertyName))
        {
            diagnostics.Add(CreateDiagnostic(
                DiagnosticDescriptors.GeneratedMemberCollision,
                methodLocation,
                capabilityPropertyName,
                exportDisplayName,
                typeName));
            return false;
        }

        return true;
    }

    private static bool IsPrimaryAttributedDeclaration(
        INamedTypeSymbol typeSymbol,
        ClassDeclarationSyntax currentDeclaration)
    {
        SyntaxReference? first = null;
        foreach (var syntaxRef in typeSymbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is not ClassDeclarationSyntax candidate
                || !candidate.AttributeLists.Any())
            {
                continue;
            }

            if (first is null || CompareSyntaxReferences(syntaxRef, first) < 0)
            {
                first = syntaxRef;
            }
        }

        return first is null || ReferenceEquals(first.GetSyntax(), currentDeclaration);
    }

    private static int CompareSyntaxReferences(SyntaxReference left, SyntaxReference right)
    {
        var pathCompare = StringComparer.Ordinal.Compare(left.SyntaxTree.FilePath, right.SyntaxTree.FilePath);
        if (pathCompare != 0)
        {
            return pathCompare;
        }

        return left.Span.Start.CompareTo(right.Span.Start);
    }

    private static bool ValidateApiTypeDeclaration(
        INamedTypeSymbol typeSymbol,
        ClassDeclarationSyntax classDeclaration,
        LocationInfo typeLocation,
        List<DiagnosticInfo> diagnostics)
    {
        var errorMessage = GetApiTypeValidationError(typeSymbol, classDeclaration);
        if (errorMessage is null)
        {
            return true;
        }

        diagnostics.Add(CreateDiagnostic(
            DiagnosticDescriptors.InvalidNativeApiDeclaration,
            typeLocation,
            typeSymbol.Name,
            errorMessage));
        return false;
    }

    private static string? GetApiTypeValidationError(
        INamedTypeSymbol typeSymbol,
        ClassDeclarationSyntax classDeclaration)
    {
        if (typeSymbol.ContainingType is not null)
        {
            return "nested types are not supported; declare a top-level sealed partial class.";
        }

        if (typeSymbol.IsGenericType)
        {
            return "generic types are not supported; declare a non-generic sealed partial class.";
        }

        if (typeSymbol.IsStatic || typeSymbol.IsAbstract)
        {
            return "type must be a non-static, non-abstract sealed partial class.";
        }

        if (!typeSymbol.IsSealed)
        {
            return "type must be declared sealed.";
        }

        if (HasFileModifier(typeSymbol))
        {
            return "file-scoped classes cannot be extended by generated partial files.";
        }

        if (!HasPartialModifier(classDeclaration))
        {
            return "type must be declared partial.";
        }

        return null;
    }

    private static bool ValidateExportMethodDeclaration(
        IMethodSymbol method,
        string? exportName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics)
    {
        string? errorMessage = null;
        if (method.IsStatic)
        {
            errorMessage = "method must be an instance method, not static.";
        }
        else if (method.IsGenericMethod)
        {
            errorMessage = "generic methods are not supported.";
        }
        else if (!method.IsPartialDefinition || method.PartialImplementationPart is not null)
        {
            errorMessage = "method must be a defining partial method declaration without an existing implementation body.";
        }
        else if (exportName is null || string.IsNullOrWhiteSpace(exportName) || exportName.IndexOf('\0') >= 0)
        {
            errorMessage = "export symbol name must be a non-empty string without NUL characters.";
        }

        if (errorMessage is null)
        {
            return true;
        }

        diagnostics.Add(CreateDiagnostic(
            DiagnosticDescriptors.InvalidNativeExportDeclaration,
            methodLocation,
            method.Name,
            errorMessage));
        return false;
    }

    private static NativeExportModel BuildExportModel(
        IMethodSymbol method,
        string exportName,
        EquatableArray<string> alternateNames,
        bool optional,
        bool setLastError,
        NativeCallingConventionKind callingConvention)
    {
        var returnsVoid = method.ReturnType.SpecialType == SpecialType.System_Void;
        var returnTypeName = RawAbiTypeValidator.FormatTypeForDeclaration(method.ReturnType);
        var canonicalReturnType = RawAbiTypeValidator.FormatCanonicalType(method.ReturnType);
        var requiresUnsafe = RawAbiTypeValidator.TypeRequiresUnsafe(method.ReturnType);

        var parametersBuilder = ImmutableArray.CreateBuilder<NativeParameterModel>(method.Parameters.Length);
        var canonicalParamParts = new string[method.Parameters.Length];
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            var paramModel = BuildParameterModel(method.Parameters[i]);
            if (paramModel.RequiresUnsafe)
            {
                requiresUnsafe = true;
            }

            canonicalParamParts[i] = paramModel.CanonicalTypeName;
            parametersBuilder.Add(paramModel);
        }

        var convLabel = callingConvention == NativeCallingConventionKind.StdCall ? "StdCall" : "Cdecl";
        var canonicalAbiKey = convLabel + "(" + string.Join(", ", canonicalParamParts) + ") -> " + canonicalReturnType;

        return new NativeExportModel(
            method.Name,
            RawAbiTypeValidator.EscapeIdentifier(method.Name),
            FormatAccessibility(method.DeclaredAccessibility),
            exportName,
            alternateNames,
            optional,
            setLastError,
            callingConvention,
            returnTypeName,
            canonicalReturnType,
            returnsVoid,
            requiresUnsafe,
            new EquatableArray<NativeParameterModel>(parametersBuilder.MoveToImmutable()),
            canonicalAbiKey);
    }

    private static NativeParameterModel BuildParameterModel(IParameterSymbol parameter)
    {
        var refKind = MapRefKind(parameter.RefKind);
        if (RawAbiTypeValidator.TryGetNativeStringAttribute(
                parameter.GetAttributes(),
                out var stringKind,
                out var stringStrict,
                out _))
        {
            var stringTypeName = parameter.NullableAnnotation == NullableAnnotation.Annotated
                ? "string?"
                : "string";
            var canonicalStringPointer = stringKind == NativeStringMarshalKind.Utf16
                ? "System.UInt16*"
                : "System.Byte*";
            return new NativeParameterModel(
                parameter.Name,
                RawAbiTypeValidator.EscapeIdentifier(parameter.Name),
                stringTypeName,
                canonicalStringPointer,
                RequiresUnsafe: false,
                refKind,
                stringKind,
                stringStrict);
        }

        var paramTypeName = RawAbiTypeValidator.FormatTypeForDeclaration(parameter.Type);
        var canonicalParamType = refKind == NativeParameterRefKind.None
            ? RawAbiTypeValidator.FormatCanonicalType(parameter.Type)
            : RawAbiTypeValidator.FormatCanonicalType(parameter.Type) + "*";
        var paramRequiresUnsafe = RawAbiTypeValidator.TypeRequiresUnsafe(parameter.Type);
        return new NativeParameterModel(
            parameter.Name,
            RawAbiTypeValidator.EscapeIdentifier(parameter.Name),
            paramTypeName,
            canonicalParamType,
            paramRequiresUnsafe,
            refKind,
            NativeStringMarshalKind.None,
            StringMarshalStrict: true);
    }

    private static NativeParameterRefKind MapRefKind(RefKind refKind)
    {
        return refKind switch
        {
            RefKind.Ref => NativeParameterRefKind.Ref,
            RefKind.Out => NativeParameterRefKind.Out,
            RefKind.In => NativeParameterRefKind.In,
            RefKind.RefReadOnlyParameter => NativeParameterRefKind.RefReadOnly,
            _ => NativeParameterRefKind.None,
        };
    }

    private static NativeCallingConventionKind ExtractApiCallingConvention(
        ImmutableArray<AttributeData> attributes,
        out string invalidLabel)
    {
        invalidLabel = "none specified";
        var attribute = FindAttribute(attributes, NativeApiAttributeMetadataName);
        if (attribute is null || attribute.ConstructorArguments.Length == 0)
        {
            return NativeCallingConventionKind.None;
        }

        return ParseCallingConventionValue(attribute.ConstructorArguments[0].Value, out invalidLabel);
    }

    private static bool ExtractApiSetLastError(ImmutableArray<AttributeData> attributes)
    {
        var attribute = FindAttribute(attributes, NativeApiAttributeMetadataName);
        if (attribute is null)
        {
            return false;
        }

        foreach (var named in attribute.NamedArguments)
        {
            if (string.Equals(named.Key, "SetLastError", StringComparison.Ordinal)
                && named.Value.Value is bool flag)
            {
                return flag;
            }
        }

        return false;
    }

    private static bool ResolveEffectiveSetLastError(
        AttributeData exportAttribute,
        bool classSetLastError)
    {
        foreach (var named in exportAttribute.NamedArguments)
        {
            if (string.Equals(named.Key, "SetLastError", StringComparison.Ordinal)
                && named.Value.Value is bool flag)
            {
                return flag;
            }
        }

        return classSetLastError;
    }

    private static NativeCallingConventionKind ResolveEffectiveCallingConvention(
        AttributeData exportAttribute,
        NativeCallingConventionKind classConvention,
        string classInvalidLabel,
        out string invalidLabel)
    {
        foreach (var named in exportAttribute.NamedArguments
                     .Where(static arg => string.Equals(arg.Key, "CallingConvention", StringComparison.Ordinal)))
        {
            var methodConv = ParseCallingConventionValue(named.Value.Value, out var methodLabel);
            if (methodConv != NativeCallingConventionKind.None)
            {
                invalidLabel = methodLabel;
                return methodConv;
            }
        }

        invalidLabel = classInvalidLabel;
        return classConvention;
    }

    private static NativeCallingConventionKind ParseCallingConventionValue(
        object? rawValue,
        out string label)
    {
        if (rawValue is not int intValue || intValue == 0)
        {
            label = "none specified";
            return NativeCallingConventionKind.None;
        }

        return intValue switch
        {
            2 => Assign(NativeCallingConventionKind.Cdecl, "CallingConvention.Cdecl", out label),
            3 => Assign(NativeCallingConventionKind.StdCall, "CallingConvention.StdCall", out label),
            1 => Assign(NativeCallingConventionKind.Unsupported, "CallingConvention.Winapi", out label),
            4 => Assign(NativeCallingConventionKind.Unsupported, "CallingConvention.ThisCall", out label),
            5 => Assign(NativeCallingConventionKind.Unsupported, "CallingConvention.FastCall", out label),
            _ => Assign(
                NativeCallingConventionKind.Unsupported,
                "CallingConvention(" + intValue.ToString(CultureInfo.InvariantCulture) + ")",
                out label),
        };
    }

    private static NativeCallingConventionKind Assign(
        NativeCallingConventionKind kind,
        string value,
        out string label)
    {
        label = value;
        return kind;
    }

    private static string? ExtractExportName(
        AttributeData exportAttribute,
        string methodName)
    {
        if (exportAttribute.ConstructorArguments.Length == 0)
        {
            return methodName;
        }

        return exportAttribute.ConstructorArguments[0].Value as string;
    }

    private static EquatableArray<string> ExtractAlternateNames(
        AttributeData exportAttribute,
        string? primaryExportName,
        string methodName,
        LocationInfo methodLocation,
        List<DiagnosticInfo> diagnostics,
        out bool isValid)
    {
        isValid = true;
        if (!TryGetNamedArgument(exportAttribute, "AlternateNames", out var alternateNamesArg)
            || alternateNamesArg.IsNull
            || alternateNamesArg.Kind != TypedConstantKind.Array)
        {
            return EquatableArray<string>.Empty;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(primaryExportName))
        {
            seen.Add(primaryExportName!);
        }

        var builder = ImmutableArray.CreateBuilder<string>(alternateNamesArg.Values.Length);
        for (var i = 0; i < alternateNamesArg.Values.Length; i++)
        {
            if (!TryGetValidAlternateName(alternateNamesArg.Values[i], out var candidate))
            {
                diagnostics.Add(CreateDiagnostic(
                    DiagnosticDescriptors.InvalidNativeExportDeclaration,
                    methodLocation,
                    methodName,
                    "alternate export symbol names must be non-empty strings without NUL characters."));
                isValid = false;
                return EquatableArray<string>.Empty;
            }

            if (seen.Add(candidate))
            {
                builder.Add(candidate);
            }
        }

        return new EquatableArray<string>(builder.ToImmutable());
    }

    private static bool TryGetNamedArgument(
        AttributeData attribute,
        string argumentName,
        out TypedConstant value)
    {
        for (var i = 0; i < attribute.NamedArguments.Length; i++)
        {
            var named = attribute.NamedArguments[i];
            if (string.Equals(named.Key, argumentName, StringComparison.Ordinal))
            {
                value = named.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool TryGetValidAlternateName(
        TypedConstant element,
        out string candidate)
    {
        if (element.Value is string value
            && !string.IsNullOrWhiteSpace(value)
            && value.IndexOf('\0') < 0)
        {
            candidate = value;
            return true;
        }

        candidate = string.Empty;
        return false;
    }

    private static bool ExtractOptionalFlag(AttributeData exportAttribute)
    {
        return TryGetNamedArgument(exportAttribute, "Optional", out var optionalArg)
               && optionalArg.Value is bool optionalValue
               && optionalValue;
    }

    private static bool HasUnmanagedLibraryConstructor(INamedTypeSymbol typeSymbol)
    {
        return typeSymbol.InstanceConstructors.Any(
            static constructor => !constructor.IsImplicitlyDeclared
                                  && constructor.Parameters.Length == 1
                                  && string.Equals(
                                      constructor.Parameters[0].Type.ToDisplayString(CanonicalMetadataFormat),
                                      UnmanagedLibraryMetadataName,
                                      StringComparison.Ordinal));
    }

    private static HashSet<string> CollectExistingMemberNames(INamedTypeSymbol typeSymbol)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in typeSymbol.GetMembers().Where(static m => !m.IsImplicitlyDeclared))
        {
            names.Add(member.Name);
        }

        return names;
    }

    private static bool HasPartialModifier(ClassDeclarationSyntax classDeclaration)
    {
        return classDeclaration.Modifiers.Any(static modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
    }

    private static bool HasFileModifier(INamedTypeSymbol typeSymbol)
    {
        return typeSymbol.DeclaringSyntaxReferences
            .Select(static syntaxRef => syntaxRef.GetSyntax())
            .OfType<ClassDeclarationSyntax>()
            .Any(static decl => decl.Modifiers.Any(static modifier => modifier.IsKind(SyntaxKind.FileKeyword)));
    }

    private static AttributeData? FindAttribute(
        ImmutableArray<AttributeData> attributes,
        string fullMetadataName)
    {
        foreach (var attribute in attributes)
        {
            var name = attribute.AttributeClass?.ToDisplayString(CanonicalMetadataFormat);
            if (string.Equals(name, fullMetadataName, StringComparison.Ordinal))
            {
                return attribute;
            }
        }

        return null;
    }

    private static LocationInfo GetMethodLocation(
        IMethodSymbol methodSymbol,
        LocationInfo fallback)
    {
        foreach (var syntaxRef in methodSymbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is MethodDeclarationSyntax methodSyntax)
            {
                return LocationInfo.FromLocation(methodSyntax.Identifier.GetLocation());
            }
        }

        foreach (var location in methodSymbol.Locations)
        {
            if (location.IsInSource)
            {
                return LocationInfo.FromLocation(location);
            }
        }

        return fallback;
    }

    private static string BuildHintName(
        string rawNamespace,
        string typeName)
    {
        var prefix = string.IsNullOrEmpty(rawNamespace)
            ? "Global." + typeName
            : rawNamespace + "." + typeName;
        var sanitized = prefix
            .Replace('@', '_')
            .Replace('<', '_')
            .Replace('>', '_')
            .Replace(' ', '_');
        return sanitized + ".NativeApi.g.cs";
    }

    private static string FormatAccessibility(Accessibility accessibility)
    {
        return accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Private => "private",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.ProtectedAndInternal => "private protected",
            _ => "private",
        };
    }

    private static int CompareExports(NativeExportModel left, NativeExportModel right)
    {
        var nameCompare = StringComparer.Ordinal.Compare(left.MethodName, right.MethodName);
        if (nameCompare != 0)
        {
            return nameCompare;
        }

        var countCompare = left.Parameters.Length.CompareTo(right.Parameters.Length);
        if (countCompare != 0)
        {
            return countCompare;
        }

        var abiCompare = StringComparer.Ordinal.Compare(left.CanonicalAbiKey, right.CanonicalAbiKey);
        if (abiCompare != 0)
        {
            return abiCompare;
        }

        return StringComparer.Ordinal.Compare(left.ExportName, right.ExportName);
    }

    private static int CompareDiagnostics(DiagnosticInfo left, DiagnosticInfo right)
    {
        var fileCompare = StringComparer.Ordinal.Compare(left.Location.FilePath, right.Location.FilePath);
        if (fileCompare != 0)
        {
            return fileCompare;
        }

        var spanCompare = left.Location.TextSpan.Start.CompareTo(right.Location.TextSpan.Start);
        if (spanCompare != 0)
        {
            return spanCompare;
        }

        return StringComparer.Ordinal.Compare(left.Descriptor.Id, right.Descriptor.Id);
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
