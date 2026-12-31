using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators.Test;

internal sealed record GeneratorRunOutcome(
    ImmutableArray<Diagnostic> GeneratorDiagnostics,
    ImmutableArray<Diagnostic> CompilationErrors,
    ImmutableArray<GeneratedSourceResult> GeneratedSources,
    GeneratorDriverRunResult RunResult,
    GeneratorDriver Driver,
    Compilation InputCompilation);
