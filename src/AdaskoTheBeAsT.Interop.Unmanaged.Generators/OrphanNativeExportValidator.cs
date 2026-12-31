using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal static class OrphanNativeExportValidator
{
    private static readonly SymbolDisplayFormat CanonicalMetadataFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.None);

    public static DiagnosticInfo? ExtractOrphanDiagnostic(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not IMethodSymbol methodSymbol)
        {
            return null;
        }

        var containingType = methodSymbol.ContainingType;
        if (containingType is not null && HasNativeApiAttribute(containingType))
        {
            return null;
        }

        Location rawLocation;
        if (context.TargetNode is MethodDeclarationSyntax methodSyntax)
        {
            rawLocation = methodSyntax.Identifier.GetLocation();
        }
        else if (methodSymbol.Locations.Length > 0)
        {
            rawLocation = methodSymbol.Locations[0];
        }
        else
        {
            rawLocation = Location.None;
        }

        return new DiagnosticInfo(
            DiagnosticDescriptors.InvalidNativeExportDeclaration,
            LocationInfo.FromLocation(rawLocation),
            new EquatableArray<string>(
                ImmutableArray.Create(
                    methodSymbol.Name,
                    "containing type must be annotated with [NativeApi].")));
    }

    private static bool HasNativeApiAttribute(INamedTypeSymbol typeSymbol)
    {
        foreach (var attribute in typeSymbol.GetAttributes())
        {
            var name = attribute.AttributeClass?.ToDisplayString(CanonicalMetadataFormat);
            if (string.Equals(name, NativeApiModelExtractor.NativeApiAttributeMetadataName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
