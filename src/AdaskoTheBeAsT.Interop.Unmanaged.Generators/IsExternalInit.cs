using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

// IDE0130 disabled: this polyfill MUST live in System.Runtime.CompilerServices for
// the C# compiler to recognize it as the init-only setter / record marker type.
// MA0182 disabled: the type is referenced by the compiler when emitting init setters
// and records on netstandard2.0, even though no source code references it directly.
#pragma warning disable IDE0130, MA0182
namespace System.Runtime.CompilerServices;

[ExcludeFromCodeCoverage]
[EditorBrowsable(EditorBrowsableState.Never)]
internal static class IsExternalInit;
#pragma warning restore IDE0130, MA0182
