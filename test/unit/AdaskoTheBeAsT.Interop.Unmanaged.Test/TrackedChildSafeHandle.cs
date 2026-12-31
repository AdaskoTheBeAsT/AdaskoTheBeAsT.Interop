using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class TrackedChildSafeHandle : DependentSafeHandle
{
    private readonly Func<nint, int> _destroy;
    private readonly bool _throwOnRelease;

    public TrackedChildSafeHandle(
        Func<nint, int> destroy,
        nint invalidHandleValue = 0,
        bool throwOnRelease = false)
        : base(invalidHandleValue)
    {
        _destroy = destroy;
        _throwOnRelease = throwOnRelease;
    }

    protected override bool ReleaseChildHandle(nint childHandle)
    {
        if (_throwOnRelease)
        {
            throw new InvalidOperationException("Simulated native release fault.");
        }

        return _destroy(childHandle) != 0;
    }
}
