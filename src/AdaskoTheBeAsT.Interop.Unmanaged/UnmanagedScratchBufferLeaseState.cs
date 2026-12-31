using System;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

#pragma warning disable SA1121

internal sealed class UnmanagedScratchBufferLeaseState(
    UnmanagedScratchBuffer owner,
    IntPtr pointer)
{
    private UnmanagedScratchBuffer? _owner = owner;
    private IntPtr _pointer = pointer;

    public IntPtr Pointer => Volatile.Read(ref _pointer);

    public bool IsDisposed => Volatile.Read(ref _owner) is null;

    public void Release()
    {
        var currentOwner = Interlocked.Exchange(ref _owner, value: null);
        if (currentOwner is null)
        {
            return;
        }

        Volatile.Write(ref _pointer, IntPtr.Zero);
        currentOwner.DangerousRelease();
    }
}
