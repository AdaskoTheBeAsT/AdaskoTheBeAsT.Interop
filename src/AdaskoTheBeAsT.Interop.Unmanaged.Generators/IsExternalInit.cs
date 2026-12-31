using System.ComponentModel;

namespace System.Runtime.CompilerServices;

#pragma warning disable S2094 // Compiler-required polyfill type for init-only properties and records on netstandard2.0.
[EditorBrowsable(EditorBrowsableState.Never)]
internal static class IsExternalInit
{
}
#pragma warning restore S2094
