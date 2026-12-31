namespace AdaskoTheBeAsT.Interop.Execution;

internal sealed class VersionedResourceSnapshot<TResource>
    where TResource : class
{
    private readonly Action<TResource>? _releaseResource;
    private int _refCount = 1;

    public VersionedResourceSnapshot(
        long version,
        TResource resource,
        DateTimeOffset loadedAtUtc,
        Action<TResource>? releaseResource)
    {
        Version = version;
        Resource = resource;
        LoadedAtUtc = loadedAtUtc;
        _releaseResource = releaseResource;
    }

    public long Version { get; }

    public TResource Resource { get; }

    public DateTimeOffset LoadedAtUtc { get; }

    public bool TryAddRef()
    {
        while (true)
        {
            var current = Volatile.Read(ref _refCount);
            if (current <= 0)
            {
                return false;
            }

            if (current == int.MaxValue)
            {
                throw new OverflowException("Maximum concurrent leases exceeded for this resource snapshot.");
            }

            if (Interlocked.CompareExchange(ref _refCount, current + 1, current) == current)
            {
                return true;
            }
        }
    }

    public void Release()
    {
        if (Interlocked.Decrement(ref _refCount) == 0)
        {
            ReleaseResource(Resource, _releaseResource);
        }
    }

    internal static void ReleaseResource(
        TResource resource,
        Action<TResource>? releaseResource)
    {
        if (releaseResource is not null)
        {
            releaseResource(resource);
        }
        else if (resource is IDisposable disposable)
        {
#pragma warning disable IDISP007 // VersionedResourceProvider takes sole ownership of installed resources and disposes them when ref count reaches zero.
            disposable.Dispose();
#pragma warning restore IDISP007
        }
    }
}
