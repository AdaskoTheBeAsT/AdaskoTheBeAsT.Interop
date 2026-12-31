namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Reference-counted lease that keeps a versioned <typeparamref name="TResource"/> snapshot alive
/// across concurrent hot swaps and provider disposal until the lease is disposed.
/// </summary>
/// <typeparam name="TResource">Type of the leased resource.</typeparam>
public sealed class VersionedResourceLease<TResource> : IDisposable
    where TResource : class
{
    private VersionedResourceSnapshot<TResource>? _snapshot;

    internal VersionedResourceLease(VersionedResourceSnapshot<TResource> snapshot)
    {
        _snapshot = snapshot;
    }

    /// <summary>
    /// Gets the monotonically increasing version number of the leased resource snapshot.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when this lease has been disposed.</exception>
    public long Version => GetSnapshot().Version;

    /// <summary>
    /// Gets the UTC timestamp when the leased resource snapshot was installed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when this lease has been disposed.</exception>
    public DateTimeOffset LoadedAtUtc => GetSnapshot().LoadedAtUtc;

    /// <summary>
    /// Gets the leased resource instance.
    /// </summary>
    /// <remarks>
    /// Do not retain references to this instance past the lifetime of this lease unless the resource
    /// creates an independently owned handle (for example a <c>DependentSafeHandle</c>).
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when this lease has been disposed.</exception>
    public TResource Resource => GetSnapshot().Resource;

    /// <summary>
    /// Gets a value indicating whether this lease has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _snapshot) is null;

    /// <summary>
    /// Releases this lease's reference to the underlying snapshot, disposing the resource when
    /// both the provider and all leases have released it. Safe to call multiple times.
    /// </summary>
    public void Dispose()
    {
        var snapshot = Interlocked.Exchange(ref _snapshot, value: null);
        snapshot?.Release();
    }

    private VersionedResourceSnapshot<TResource> GetSnapshot()
    {
        var snapshot = Volatile.Read(ref _snapshot);
#if NET8_0_OR_GREATER
        ObjectDisposedException.ThrowIf(snapshot is null, this);
        return snapshot;
#else
        return snapshot ?? throw new ObjectDisposedException(typeof(VersionedResourceLease<TResource>).Name);
#endif
    }
}
