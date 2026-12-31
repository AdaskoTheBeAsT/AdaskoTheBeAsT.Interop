using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Thread-safe, reference-counted provider for hot-swappable shared resources (such as compiled native rulesets,
/// ML models, or immutable configuration snapshots) used by concurrent readers and dedicated-thread worker sessions.
/// </summary>
/// <typeparam name="TResource">Type of the managed or native-backed resource.</typeparam>
/// <remarks>
/// <para>
/// Each installed resource snapshot starts with a reference count of <c>1</c> owned by the provider.
/// Each active <see cref="VersionedResourceLease{TResource}"/> increments the reference count while in use
/// and decrements it on disposal. When a snapshot is replaced by <see cref="Reload"/> or <see cref="Swap(TResource)"/>,
/// or when the provider is disposed, the provider releases its own reference immediately; the resource itself
/// is disposed (or passed to the custom release callback) deterministically once the last outstanding lease completes.
/// </para>
/// <para>
/// Worker sessions can check <see cref="TryAcquireIfChanged(long, out VersionedResourceLease{TResource}?)"/>
/// on their hot path to achieve a lock-free, allocation-free steady-state version check while safely leasing
/// replacement snapshots whenever a hot reload occurs.
/// </para>
/// </remarks>
public sealed class VersionedResourceProvider<TResource> : IVersionedResourceProvider<TResource>
    where TResource : class
{
    private static readonly string TypeName = typeof(VersionedResourceProvider<TResource>).Name;

    private readonly Func<TResource>? _resourceFactory;
    private readonly Action<TResource>? _releaseResource;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
    private readonly Lock _reloadGate = new();
#else
    private readonly object _gate = new();
    private readonly object _reloadGate = new();
#endif

    private VersionedResourceSnapshot<TResource>? _current;
    private long _version;
    private long _currentVersion;
    private int _disposed;

    /// <summary>
    /// Initializes a factory-backed <see cref="VersionedResourceProvider{TResource}"/>.
    /// </summary>
    /// <param name="resourceFactory">Factory invoked on initial load (lazy or eager) and on each <see cref="Reload"/>.</param>
    /// <param name="releaseResource">
    /// Optional custom release callback invoked when a snapshot's reference count reaches zero.
    /// When <see langword="null"/>, resources implementing <see cref="IDisposable"/> are disposed automatically.
    /// </param>
    /// <param name="loadImmediately">
    /// When <see langword="true"/>, invokes <paramref name="resourceFactory"/> during construction so version <c>1</c>
    /// is available immediately; when <see langword="false"/> (default), defers loading until the first
    /// <see cref="Acquire"/> or <see cref="Reload"/> call.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resourceFactory"/> is <see langword="null"/>.</exception>
    public VersionedResourceProvider(
        Func<TResource> resourceFactory,
        Action<TResource>? releaseResource = null,
        bool loadImmediately = false)
    {
        _resourceFactory = resourceFactory ?? throw new ArgumentNullException(nameof(resourceFactory));
        _releaseResource = releaseResource;

        if (loadImmediately)
        {
            _ = Reload();
        }
    }

    /// <summary>
    /// Initializes a manual (push-based) <see cref="VersionedResourceProvider{TResource}"/> with an initial resource
    /// installed as version <c>1</c>.
    /// </summary>
    /// <param name="initialResource">Initial resource instance whose lifetime transfers to this provider.</param>
    /// <param name="releaseResource">
    /// Optional custom release callback invoked when a snapshot's reference count reaches zero.
    /// When <see langword="null"/>, resources implementing <see cref="IDisposable"/> are disposed automatically.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="initialResource"/> is <see langword="null"/>.</exception>
    public VersionedResourceProvider(
        TResource initialResource,
        Action<TResource>? releaseResource = null)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(initialResource);
#else
        if (initialResource is null)
        {
            throw new ArgumentNullException(nameof(initialResource));
        }
#endif

        _releaseResource = releaseResource;
        _version = 1;
        _current = new VersionedResourceSnapshot<TResource>(
            version: 1,
            initialResource,
            DateTimeOffset.UtcNow,
            releaseResource);
        Volatile.Write(ref _currentVersion, 1);
    }

    private VersionedResourceProvider(Action<TResource>? releaseResource)
    {
        _releaseResource = releaseResource;
    }

    /// <inheritdoc />
    public event EventHandler<VersionedResourceChangedEventArgs>? ResourceChanged;

    /// <inheritdoc />
    public long CurrentVersion => Volatile.Read(ref _currentVersion);

    /// <inheritdoc />
    public bool HasResource =>
        Volatile.Read(ref _disposed) == 0
        && Volatile.Read(ref _currentVersion) > 0;

    /// <summary>
    /// Creates an initially empty manual (push-based) <see cref="VersionedResourceProvider{TResource}"/>
    /// that receives resources via <see cref="Swap(TResource)"/>.
    /// </summary>
    /// <param name="releaseResource">
    /// Optional custom release callback invoked when a snapshot's reference count reaches zero.
    /// When <see langword="null"/>, resources implementing <see cref="IDisposable"/> are disposed automatically.
    /// </param>
    /// <returns>An empty manual provider with <see cref="CurrentVersion"/> equal to <c>0</c>.</returns>
    [SuppressMessage(
        "Design",
        "MA0018:Do not declare static members on generic types",
        Justification = "Factory method constructs an initially empty VersionedResourceProvider<TResource> without requiring a separate non-generic companion type.")]
    public static VersionedResourceProvider<TResource> CreateManual(
        Action<TResource>? releaseResource = null) =>
        new(releaseResource);

    /// <inheritdoc />
    public VersionedResourceLease<TResource> Acquire()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_current?.TryAddRef() == true)
            {
                return new VersionedResourceLease<TResource>(_current);
            }
        }

        return LoadInitialAndAcquire();
    }

    /// <inheritdoc />
    public bool TryAcquire([NotNullWhen(true)] out VersionedResourceLease<TResource>? lease)
    {
        lock (_gate)
        {
            if (Volatile.Read(ref _disposed) == 0
                && _current?.TryAddRef() == true)
            {
                lease = new VersionedResourceLease<TResource>(_current);
                return true;
            }
        }

        lease = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryAcquireIfChanged(
        long knownVersion,
        [NotNullWhen(true)] out VersionedResourceLease<TResource>? lease)
    {
        if (knownVersion < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(knownVersion),
                knownVersion,
                "Known version cannot be negative.");
        }

        if (knownVersion != 0
            && CurrentVersion == knownVersion)
        {
            lease = null;
            return false;
        }

#pragma warning disable IDISP001 // Ownership transfers to caller via out lease when changed; disposed immediately when unchanged.
        var acquired = Acquire();
#pragma warning restore IDISP001
        if (acquired.Version == knownVersion)
        {
            acquired.Dispose();
            lease = null;
            return false;
        }

        lease = acquired;
        return true;
    }

    /// <inheritdoc />
    public long Reload()
    {
        var factory = _resourceFactory
            ?? throw new InvalidOperationException(
                "Reload requires a resource factory. Construct the provider with a factory delegate or call Swap instead.");

        lock (_reloadGate)
        {
            ThrowIfDisposed();
            var resource = InvokeFactory(factory);
            return Install(resource);
        }
    }

    /// <inheritdoc />
    public VersionedResourceLease<TResource> ReloadAndAcquire()
    {
        var factory = _resourceFactory
            ?? throw new InvalidOperationException(
                "Reload requires a resource factory. Construct the provider with a factory delegate or call Swap instead.");

        lock (_reloadGate)
        {
            ThrowIfDisposed();
            var resource = InvokeFactory(factory);
            return InstallAndAcquire(resource);
        }
    }

    /// <inheritdoc />
    public long Swap(TResource resource)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(resource);
#else
        if (resource is null)
        {
            throw new ArgumentNullException(nameof(resource));
        }
#endif

        lock (_reloadGate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                VersionedResourceSnapshot<TResource>.ReleaseResource(resource, _releaseResource);
                throw new ObjectDisposedException(TypeName);
            }

            return Install(resource);
        }
    }

    /// <inheritdoc />
    public VersionedResourceLease<TResource> SwapAndAcquire(TResource resource)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(resource);
#else
        if (resource is null)
        {
            throw new ArgumentNullException(nameof(resource));
        }
#endif

        lock (_reloadGate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                VersionedResourceSnapshot<TResource>.ReleaseResource(resource, _releaseResource);
                throw new ObjectDisposedException(TypeName);
            }

            return InstallAndAcquire(resource);
        }
    }

    /// <summary>
    /// Marks this provider as disposed and releases its reference to the active resource snapshot.
    /// Any outstanding <see cref="VersionedResourceLease{TResource}"/> instances keep their leased
    /// snapshot alive until they are disposed. Safe to call multiple times.
    /// </summary>
    public void Dispose()
    {
        VersionedResourceSnapshot<TResource>? previous;
        lock (_gate)
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            previous = _current;
            _current = null;
            Volatile.Write(ref _currentVersion, 0);
        }

        previous?.Release();
    }

    private static TResource InvokeFactory(Func<TResource> factory)
    {
#pragma warning disable CC0031 // Callers only pass non-null validated _resourceFactory.
        var resource = factory();
#pragma warning restore CC0031
        return resource ?? throw new InvalidOperationException("The resource factory returned null.");
    }

    private VersionedResourceLease<TResource> LoadInitialAndAcquire()
    {
        lock (_reloadGate)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                if (_current?.TryAddRef() == true)
                {
                    return new VersionedResourceLease<TResource>(_current);
                }
            }

            if (_resourceFactory is null)
            {
                throw new InvalidOperationException(
                    "No resource has been installed in this provider. Call Swap first or construct the provider with a resource factory.");
            }

            var resource = InvokeFactory(_resourceFactory);
            return InstallAndAcquire(resource);
        }
    }

    private long Install(TResource resource)
    {
        VersionedResourceSnapshot<TResource>? previous;
        long nextVersion;
        DateTimeOffset loadedAtUtc;
        var disposed = false;

        lock (_gate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                disposed = true;
                previous = null;
                nextVersion = 0;
                loadedAtUtc = default;
            }
            else
            {
                nextVersion = ++_version;
                loadedAtUtc = DateTimeOffset.UtcNow;
                var next = new VersionedResourceSnapshot<TResource>(
                    nextVersion,
                    resource,
                    loadedAtUtc,
                    _releaseResource);
                previous = _current;
                _current = next;
                Volatile.Write(ref _currentVersion, nextVersion);
            }
        }

        if (disposed)
        {
            VersionedResourceSnapshot<TResource>.ReleaseResource(resource, _releaseResource);
            throw new ObjectDisposedException(TypeName);
        }

        previous?.Release();
        ResourceChanged?.Invoke(this, new VersionedResourceChangedEventArgs(nextVersion, loadedAtUtc));
        return nextVersion;
    }

    private VersionedResourceLease<TResource> InstallAndAcquire(TResource resource)
    {
        VersionedResourceSnapshot<TResource>? previous;
        VersionedResourceLease<TResource>? lease;
        long nextVersion;
        DateTimeOffset loadedAtUtc;
        var disposed = false;

        lock (_gate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                disposed = true;
                previous = null;
                lease = null;
                nextVersion = 0;
                loadedAtUtc = default;
            }
            else
            {
                nextVersion = ++_version;
                loadedAtUtc = DateTimeOffset.UtcNow;
                var next = new VersionedResourceSnapshot<TResource>(
                    nextVersion,
                    resource,
                    loadedAtUtc,
                    _releaseResource);
                _ = next.TryAddRef();
                previous = _current;
                _current = next;
                Volatile.Write(ref _currentVersion, nextVersion);
#pragma warning disable IDISP001 // Ownership transfers to caller on return and is disposed in catch if post-install callbacks fail.
                lease = new VersionedResourceLease<TResource>(next);
#pragma warning restore IDISP001
            }
        }

        if (disposed)
        {
            VersionedResourceSnapshot<TResource>.ReleaseResource(resource, _releaseResource);
            throw new ObjectDisposedException(TypeName);
        }

        try
        {
            previous?.Release();
            ResourceChanged?.Invoke(this, new VersionedResourceChangedEventArgs(nextVersion, loadedAtUtc));
            return lease!;
        }
        catch
        {
            lease!.Dispose();
            throw;
        }
    }

    private void ThrowIfDisposed()
    {
#if NET8_0_OR_GREATER
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
#else
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(TypeName);
        }
#endif
    }
}
