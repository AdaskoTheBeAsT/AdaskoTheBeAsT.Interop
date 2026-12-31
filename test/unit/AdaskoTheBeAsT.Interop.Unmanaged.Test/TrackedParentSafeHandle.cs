using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

internal sealed class TrackedParentSafeHandle : SafeHandle
{
    private readonly Func<nint, int> _destroy;

    public TrackedParentSafeHandle(
        nint rawHandle,
        Func<nint, int> destroy)
        : base(IntPtr.Zero, ownsHandle: true)
    {
        _destroy = destroy;
        SetHandle(rawHandle);
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle()
    {
        return _destroy(handle) != 0;
    }
}
