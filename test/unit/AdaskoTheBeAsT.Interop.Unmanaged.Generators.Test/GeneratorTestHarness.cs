using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

internal static class GeneratorTestHarness
{
    private const string FrameworkStubSource = """
        namespace System
        {
            public class Object { }
            public abstract class ValueType { }
            public abstract class Enum : ValueType { }
            public struct Void { }
            public struct Boolean { }
            public struct Byte { }
            public struct SByte { }
            public struct Int16 { }
            public struct UInt16 { }
            public struct Int32 { }
            public struct UInt32 { }
            public struct Int64 { }
            public struct UInt64 { }
            public struct Single { }
            public struct Double { }
            public struct IntPtr { }
            public struct UIntPtr { }
            public struct Char { }
            public sealed class String { }
            public abstract class Attribute { }
            public abstract class Delegate { }
            public abstract class MulticastDelegate : Delegate { }
            public class Exception { public Exception() { } public Exception(string message) { } }
            public class SystemException : Exception { public SystemException(string message) : base(message) { } }
            public class ArgumentException : SystemException { public ArgumentException(string message) : base(message) { } }
            public class ArgumentNullException : ArgumentException { public ArgumentNullException(string paramName) : base(paramName) { } }
            public class InvalidOperationException : SystemException { public InvalidOperationException(string message) : base(message) { } }
            public class TypeLoadException : SystemException { public TypeLoadException(string message) : base(message) { } }
            public class EntryPointNotFoundException : TypeLoadException { public EntryPointNotFoundException(string message) : base(message) { } }
            public static class GC { public static void KeepAlive(object? obj) { } }
        }
        namespace System.Runtime.InteropServices
        {
            public enum CallingConvention { Winapi = 1, Cdecl = 2, StdCall = 3, ThisCall = 4, FastCall = 5 }
            public enum LayoutKind { Sequential = 0, Explicit = 2, Auto = 3 }
            public sealed class StructLayoutAttribute : Attribute
            {
                public StructLayoutAttribute(LayoutKind layoutKind) { }
            }
            public enum UnmanagedType { LPWStr = 21 }
            public sealed class MarshalAsAttribute : Attribute
            {
                public MarshalAsAttribute(UnmanagedType unmanagedType) { }
            }
            public sealed class InAttribute : Attribute { }
            public sealed class UnmanagedFunctionPointerAttribute : Attribute
            {
                public UnmanagedFunctionPointerAttribute(CallingConvention callingConvention) { }
                public bool SetLastError { get; set; }
            }
            public static class Marshal
            {
                public static TDelegate GetDelegateForFunctionPointer<TDelegate>(IntPtr ptr) => default!;
            }
        }
        namespace AdaskoTheBeAsT.Interop.Unmanaged
        {
            public sealed class UnmanagedLibrary
            {
                public System.IntPtr GetRequiredExport(string name) => default;
                public bool TryGetExport(string name, out System.IntPtr address) { address = default; return false; }
            }
            public sealed class NativeApiAttribute : System.Attribute
            {
                public NativeApiAttribute() { }
                public NativeApiAttribute(System.Runtime.InteropServices.CallingConvention callingConvention) { }
                public bool SetLastError { get; set; }
            }
            public sealed class NativeExportAttribute : System.Attribute
            {
                public NativeExportAttribute() { }
                public NativeExportAttribute(string name) { }
                public string[]? AlternateNames { get; set; }
                public bool Optional { get; set; }
                public System.Runtime.InteropServices.CallingConvention CallingConvention { get; set; }
                public bool SetLastError { get; set; }
            }
            public sealed class NativeUtf8Attribute : System.Attribute { }
            public sealed class NativeUtf16Attribute : System.Attribute { }
            public sealed class NativeAnsiAttribute : System.Attribute
            {
                public bool Strict { get; set; } = true;
            }
            public static class NativeUtf8Input
            {
                public static int GetNullTerminatedByteCount(string value) => 1;
                public static int WriteNullTerminated(string value, byte[] destination, int offset, int count) => 0;
            }
            public static class NativeByteString
            {
                public static void ValidateNoEmbeddedNull(string? value, string? paramName = null) { }
                public static int GetNullTerminatedAnsiByteCount(string value, bool strict = true) => 1;
                public static int WriteNullTerminatedAnsi(string value, byte[] destination, int offset, int count, bool truncate = false, bool strict = true) => 0;
            }
        }
        """;

    private static readonly Lazy<ImmutableArray<MetadataReference>> ModernReferences = new(CreateModernReferences);

    public static GeneratorRunOutcome Run(
        string source,
        bool allowUnsafe = true,
        NullableContextOptions nullableContextOptions = NullableContextOptions.Enable,
        string[]? preprocessorSymbols = null,
        IEnumerable<MetadataReference>? extraReferences = null,
        string filePath = "TestApi.cs")
    {
        return RunMultiple(
            [(filePath, source)],
            allowUnsafe,
            nullableContextOptions,
            preprocessorSymbols,
            extraReferences);
    }

    public static GeneratorRunOutcome RunMultiple(
        IReadOnlyList<(string FilePath, string Source)> sources,
        bool allowUnsafe = true,
        NullableContextOptions nullableContextOptions = NullableContextOptions.Enable,
        string[]? preprocessorSymbols = null,
        IEnumerable<MetadataReference>? extraReferences = null)
    {
        var parseOptions = new CSharpParseOptions(
            LanguageVersion.Latest,
            preprocessorSymbols: preprocessorSymbols);
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var trees = sources
            .Select(s => CSharpSyntaxTree.ParseText(s.Source, parseOptions, path: s.FilePath, cancellationToken: cancellationToken))
            .ToArray();

        var references = extraReferences is null
            ? ModernReferences.Value
            : ModernReferences.Value.AddRange(extraReferences);

        var compilation = CSharpCompilation.Create(
            assemblyName: "GeneratorConsumerTests",
            syntaxTrees: trees,
            references: references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: allowUnsafe,
                nullableContextOptions: nullableContextOptions));

        return ExecuteGenerator(compilation, parseOptions);
    }

    public static GeneratorRunOutcome RunFrameworkFallbackMode(
        string source,
        bool allowUnsafe = false)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var trees = new[]
        {
            CSharpSyntaxTree.ParseText(FrameworkStubSource, parseOptions, path: "FrameworkStubs.cs", cancellationToken: cancellationToken),
            CSharpSyntaxTree.ParseText(source, parseOptions, path: "FrameworkConsumer.cs", cancellationToken: cancellationToken),
        };

        var compilation = CSharpCompilation.Create(
            assemblyName: "FrameworkFallbackTests",
            syntaxTrees: trees,
            references: [],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: allowUnsafe,
                nullableContextOptions: NullableContextOptions.Enable));

        return ExecuteGenerator(compilation, parseOptions);
    }

    public static MetadataReference CompileExternalAssembly(
        string assemblyName,
        string source)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, parseOptions, path: assemblyName + ".cs", cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            syntaxTrees: [tree],
            references: ModernReferences.Value,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable));

        using var ms = new MemoryStream();
        var emit = compilation.Emit(ms, cancellationToken: cancellationToken);
        if (!emit.Success)
        {
            var errors = string.Join(Environment.NewLine, emit.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error));
            throw new InvalidOperationException($"Failed to compile external helper assembly '{assemblyName}': {errors}");
        }

        ms.Position = 0;
        return MetadataReference.CreateFromImage(ms.ToArray());
    }

    private static GeneratorRunOutcome ExecuteGenerator(
        CSharpCompilation compilation,
        CSharpParseOptions parseOptions)
    {
        var driver = CSharpGeneratorDriver.Create(
            generators: [new NativeApiGenerator().AsSourceGenerator()],
            parseOptions: parseOptions,
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var updatedDriver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var outputCompilation,
            out var generatorDiagnostics,
            cancellationToken);

        var runResult = updatedDriver.GetRunResult();
        var generatedSources = runResult.Results
            .SelectMany(static r => r.GeneratedSources)
            .ToImmutableArray();

        var compilationErrors = outputCompilation
            .GetDiagnostics(cancellationToken)
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();

        return new GeneratorRunOutcome(
            generatorDiagnostics,
            compilationErrors,
            generatedSources,
            runResult,
            updatedDriver,
            compilation);
    }

    private static ImmutableArray<MetadataReference> CreateModernReferences()
    {
        var trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        var builder = ImmutableArray.CreateBuilder<MetadataReference>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(trustedAssemblies))
        {
            foreach (var path in trustedAssemblies.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path)
                    && File.Exists(path)
                    && seen.Add(path))
                {
                    builder.Add(MetadataReference.CreateFromFile(path));
                }
            }
        }

        var unmanagedPath = typeof(UnmanagedLibrary).Assembly.Location;
        if (seen.Add(unmanagedPath))
        {
            builder.Add(MetadataReference.CreateFromFile(unmanagedPath));
        }

        var marshalPath = typeof(CallingConvention).Assembly.Location;
        if (seen.Add(marshalPath))
        {
            builder.Add(MetadataReference.CreateFromFile(marshalPath));
        }

        return builder.ToImmutable();
    }
}
