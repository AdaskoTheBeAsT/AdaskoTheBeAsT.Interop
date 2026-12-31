using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal static class MetadataStructLayoutInspector
{
    private static readonly SymbolDisplayFormat NamespaceFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.None);

    public static bool TryGetLayoutKind(
        Compilation compilation,
        INamedTypeSymbol structType,
        out LayoutKind layoutKind)
    {
        layoutKind = LayoutKind.Auto;

        if (structType.ContainingAssembly is null)
        {
            return false;
        }

        if (compilation.GetMetadataReference(structType.ContainingAssembly) is not PortableExecutableReference peReference)
        {
            return false;
        }

        try
        {
            using var metadata = peReference.GetMetadata();
            if (metadata is AssemblyMetadata assemblyMetadata)
            {
                foreach (var module in assemblyMetadata.GetModules())
                {
                    if (TryFindLayoutInModule(module, structType, out layoutKind))
                    {
                        return true;
                    }
                }
            }
            else if (metadata is ModuleMetadata singleModule)
            {
                return TryFindLayoutInModule(singleModule, structType, out layoutKind);
            }
        }
        catch (Exception ex) when (ex is BadImageFormatException or ObjectDisposedException or System.IO.IOException)
        {
            return false;
        }

        return false;
    }

    private static bool TryFindLayoutInModule(
        ModuleMetadata module,
        INamedTypeSymbol structType,
        out LayoutKind layoutKind)
    {
        layoutKind = LayoutKind.Auto;
        var reader = module.GetMetadataReader();
        var chain = BuildContainingTypeChain(structType);
        var outermost = chain[0];
        var expectedNamespace = outermost.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : outermost.ContainingNamespace.ToDisplayString(NamespaceFormat);

        foreach (var handle in reader.TypeDefinitions)
        {
            var candidate = reader.GetTypeDefinition(handle);
            if (candidate.IsNested)
            {
                continue;
            }

            if (!reader.StringComparer.Equals(candidate.Name, outermost.MetadataName)
                || !reader.StringComparer.Equals(candidate.Namespace, expectedNamespace))
            {
                continue;
            }

            if (TryWalkNestedChain(reader, candidate, chain, out var target))
            {
                return TryMapLayoutFlags(target.Attributes, out layoutKind);
            }
        }

        return false;
    }

    private static List<INamedTypeSymbol> BuildContainingTypeChain(INamedTypeSymbol structType)
    {
        var chain = new List<INamedTypeSymbol>();
        for (var current = structType; current is not null; current = current.ContainingType)
        {
            chain.Add(current);
        }

        chain.Reverse();
        return chain;
    }

    private static bool TryWalkNestedChain(
        MetadataReader reader,
        TypeDefinition outermostDef,
        List<INamedTypeSymbol> chain,
        out TypeDefinition target)
    {
        var current = outermostDef;
        for (var i = 1; i < chain.Count; i++)
        {
            var expectedNestedName = chain[i].MetadataName;
            var found = false;
            foreach (var nestedHandle in current.GetNestedTypes())
            {
                var nestedDef = reader.GetTypeDefinition(nestedHandle);
                if (reader.StringComparer.Equals(nestedDef.Name, expectedNestedName))
                {
                    current = nestedDef;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                target = default;
                return false;
            }
        }

        target = current;
        return true;
    }

    private static bool TryMapLayoutFlags(
        TypeAttributes attributes,
        out LayoutKind layoutKind)
    {
        switch (attributes & TypeAttributes.LayoutMask)
        {
            case TypeAttributes.SequentialLayout:
                layoutKind = LayoutKind.Sequential;
                return true;
            case TypeAttributes.ExplicitLayout:
                layoutKind = LayoutKind.Explicit;
                return true;
            case TypeAttributes.AutoLayout:
                layoutKind = LayoutKind.Auto;
                return true;
            default:
                layoutKind = LayoutKind.Auto;
                return false;
        }
    }
}
