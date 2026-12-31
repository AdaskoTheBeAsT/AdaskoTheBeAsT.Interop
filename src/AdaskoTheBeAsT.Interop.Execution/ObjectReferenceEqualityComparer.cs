using System.Runtime.CompilerServices;

namespace AdaskoTheBeAsT.Interop.Execution;

internal sealed class ObjectReferenceEqualityComparer : IEqualityComparer<object>
{
    private ObjectReferenceEqualityComparer()
    {
    }

    public static ObjectReferenceEqualityComparer Instance { get; } = new();

    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
}
