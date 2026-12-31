using System;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class TrackingDisposableRoot : IDisposable
{
    private int _disposeCount;

    public int DisposeCount => Volatile.Read(ref _disposeCount);

    public bool IsDisposed => DisposeCount > 0;

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeCount);
    }
}
