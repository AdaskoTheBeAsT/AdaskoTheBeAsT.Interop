using System;
using System.Collections.Generic;

namespace AdaskoTheBeAsT.Interop.COM.Test;

#pragma warning disable SA1121 // Match IntPtr interface signatures.

internal sealed class FakeComActivationScope : IComActivationScope
{
    private readonly Action? _onDispose;

    public FakeComActivationScope(
        bool isUsingNanoServerFallback = false,
        Action? onDispose = null)
    {
        IsUsingNanoServerFallback = isUsingNanoServerFallback;
        _onDispose = onDispose;
    }

    public bool IsReleased { get; private set; }

    public bool IsUsingNanoServerFallback { get; }

    public IReadOnlyList<IntPtr> LoadedModuleHandles => [];

    public void TrackObject(object comObject) => _ = comObject;

    public ComCreateResult<object> CreateInstance(Guid clsid, int moduleIndex = 0, bool trackObject = true)
        => new() { Success = false };

    public ComCreateResult<TInterface> CreateInstance<TInterface>(Guid clsid, int moduleIndex = 0, bool trackObject = true)
        where TInterface : class
        => new() { Success = false };

    public Result PumpPendingMessages(int maxBatch = 64)
        => new() { Success = true };

    public void Dispose()
    {
        IsReleased = true;
        _onDispose?.Invoke();
    }
}
