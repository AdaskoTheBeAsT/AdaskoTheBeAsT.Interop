using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class TrackedChildSafeHandle(
    Func<nint, int> destroy,
    nint invalidHandleValue = 0,
    bool throwOnRelease = false) : DependentSafeHandle(invalidHandleValue)
{
    protected override bool ReleaseChildHandle(nint childHandle)
    {
        if (throwOnRelease)
        {
            throw new InvalidOperationException("Simulated native release fault.");
        }

        return (destroy?.Invoke(childHandle) ?? 0) != 0;
    }
}
