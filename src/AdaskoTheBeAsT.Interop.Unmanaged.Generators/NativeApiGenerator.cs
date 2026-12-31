using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

/// <summary>
/// Incremental Roslyn source generator for instance-bound <c>[NativeApi]</c> and <c>[NativeExport]</c>
/// native function pointer bindings backed by <c>UnmanagedLibrary</c>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class NativeApiGenerator : IIncrementalGenerator
{
    private const string NativeUtf8ScopeMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeUtf8Scope";
    private const string NativeUtf8InputMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeUtf8Input";
    private const string NativeAnsiScopeMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeAnsiScope";
    private const string NativeByteStringMetadataName = "AdaskoTheBeAsT.Interop.Unmanaged.NativeByteString";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var capabilities = context.CompilationProvider.Select(
            static (compilation, _) => ExtractCapabilities(compilation));

        var apiModels = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                NativeApiModelExtractor.NativeApiAttributeMetadataName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: NativeApiModelExtractor.Extract)
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName("NativeApiModels");

        var apiWithCapabilities = apiModels
            .Combine(capabilities)
            .WithTrackingName("NativeApiWithCapabilities");

        context.RegisterSourceOutput(
            apiWithCapabilities,
            static (productionContext, pair) => EmitApiSource(productionContext, pair.Left, pair.Right));

        var orphanExports = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                NativeApiModelExtractor.NativeExportAttributeMetadataName,
                predicate: static (node, _) => node is MethodDeclarationSyntax,
                transform: OrphanNativeExportValidator.ExtractOrphanDiagnostic)
            .Where(static diag => diag is not null)
            .Select(static (diag, _) => diag!)
            .WithTrackingName("OrphanNativeExports");

        context.RegisterSourceOutput(
            orphanExports,
            static (productionContext, diag) => productionContext.ReportDiagnostic(diag.CreateDiagnostic()));
    }

    private static CompilationCapabilities ExtractCapabilities(Compilation compilation)
    {
        var allowUnsafe = compilation.Options is CSharpCompilationOptions csharpOptions
                          && csharpOptions.AllowUnsafe;
        var supportsFunctionPointers =
            compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.CallConvCdecl") is not null
            && compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.CallConvStdcall") is not null;
        var marshalType = compilation.GetTypeByMetadataName("System.Runtime.InteropServices.Marshal");
        var supportsLastSystemError =
            marshalType is not null
            && marshalType.GetMembers("GetLastSystemError").Length > 0
            && marshalType.GetMembers("SetLastSystemError").Length > 0
            && marshalType.GetMembers("SetLastPInvokeError").Length > 0;
        var utf8InputType = compilation.GetTypeByMetadataName(NativeUtf8InputMetadataName);
        var supportsNativeUtf8Scope =
            compilation.GetTypeByMetadataName(NativeUtf8ScopeMetadataName) is not null
            && utf8InputType is not null
            && utf8InputType.GetMembers("RentNullTerminated").Length > 0;
        var byteStringType = compilation.GetTypeByMetadataName(NativeByteStringMetadataName);
        var supportsNativeAnsiScope =
            compilation.GetTypeByMetadataName(NativeAnsiScopeMetadataName) is not null
            && byteStringType is not null
            && byteStringType.GetMembers("RentNullTerminatedAnsi").Length > 0;
        return new CompilationCapabilities(
            allowUnsafe,
            supportsFunctionPointers,
            supportsLastSystemError,
            supportsNativeUtf8Scope,
            supportsNativeAnsiScope);
    }

    private static void EmitApiSource(
        SourceProductionContext productionContext,
        NativeApiModel model,
        CompilationCapabilities capabilities)
    {
        for (var i = 0; i < model.Diagnostics.Length; i++)
        {
            productionContext.ReportDiagnostic(model.Diagnostics[i].CreateDiagnostic());
        }

        if (!model.CanEmit)
        {
            return;
        }

        var useFunctionPointers = ShouldUseFunctionPointers(model, capabilities);
        var requiresUnsafe = useFunctionPointers || HasAnyUnsafeExport(model);
        if (requiresUnsafe && !capabilities.AllowUnsafe)
        {
            var unsafeDiag = new DiagnosticInfo(
                DiagnosticDescriptors.UnsafeCodeRequired,
                model.TypeLocation,
                new EquatableArray<string>(ImmutableArray.Create(model.TypeName)));
            productionContext.ReportDiagnostic(unsafeDiag.CreateDiagnostic());
            return;
        }

        var source = NativeApiSourceEmitter.Emit(model, capabilities, useFunctionPointers);
        productionContext.AddSource(model.HintName, SourceText.From(source, Encoding.UTF8));
    }

    private static bool ShouldUseFunctionPointers(
        NativeApiModel model,
        CompilationCapabilities capabilities)
    {
        if (!capabilities.SupportsFunctionPointers)
        {
            return false;
        }

        if (capabilities.SupportsLastSystemError)
        {
            return true;
        }

        for (var i = 0; i < model.Exports.Length; i++)
        {
            if (model.Exports[i].SetLastError)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasAnyUnsafeExport(NativeApiModel model)
    {
        for (var i = 0; i < model.Exports.Length; i++)
        {
            if (model.Exports[i].RequiresUnsafeSignature)
            {
                return true;
            }
        }

        return false;
    }
}
