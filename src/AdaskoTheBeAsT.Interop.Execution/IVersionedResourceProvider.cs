using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Manages hot-swappable, reference-counted snapshots of a shared <typeparamref name="TResource"/>
/// so concurrent readers and worker sessions can safely read or refresh without blocking reloads
/// or observing use-after-free disposal.
/// </summary>
/// <typeparam name="TResource">Type of the managed or native-backed resource.</typeparam>
public interface IVersionedResourceProvider<TResource> : IDisposable
    where TResource : class
{
    /// <summary>
    /// Raised after a new resource version has been atomically installed.
    /// </summary>
    event EventHandler<VersionedResourceChangedEventArgs>? ResourceChanged;

    /// <summary>
    /// Gets the monotonically increasing version number of the active resource snapshot,
    /// or <c>0</c> if no resource has been installed yet or the provider has been disposed.
    /// </summary>
    long CurrentVersion { get; }

    /// <summary>
    /// Gets a value indicating whether an active resource snapshot is currently installed
    /// and the provider has not been disposed.
    /// </summary>
    bool HasResource { get; }

    /// <summary>
    /// Acquires a reference-counted lease to the active resource snapshot, triggering lazy initial
    /// loading when a resource factory is configured and no snapshot has been loaded yet.
    /// </summary>
    /// <returns>An owned <see cref="VersionedResourceLease{TResource}"/> that must be disposed by the caller.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the provider has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no resource has been installed and no resource factory was configured, or when the factory returned <see langword="null"/>.
    /// </exception>
    VersionedResourceLease<TResource> Acquire();

    /// <summary>
    /// Attempts to acquire a reference-counted lease to an already-installed resource snapshot
    /// without invoking a resource factory or throwing if unloaded or disposed.
    /// </summary>
    /// <param name="lease">Receives the acquired lease when <see langword="true"/> is returned; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if an active snapshot was leased; otherwise <see langword="false"/>.</returns>
    bool TryAcquire([NotNullWhen(true)] out VersionedResourceLease<TResource>? lease);

    /// <summary>
    /// Acquires a lease only when the active resource version differs from <paramref name="knownVersion"/>
    /// (or when <paramref name="knownVersion"/> is <c>0</c>). Uses a lock-free version check on the steady-state fast path.
    /// </summary>
    /// <param name="knownVersion">The version most recently observed by the caller, or <c>0</c> on initial load.</param>
    /// <param name="lease">Receives the new lease when <see langword="true"/> is returned; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> if a newer snapshot was leased; <see langword="false"/> if <paramref name="knownVersion"/>
    /// is still current.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="knownVersion"/> is negative.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the provider has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no resource has been installed and no resource factory was configured.
    /// </exception>
    bool TryAcquireIfChanged(
        long knownVersion,
        [NotNullWhen(true)] out VersionedResourceLease<TResource>? lease);

    /// <summary>
    /// Invokes the configured resource factory, atomically installs the returned resource as the next version,
    /// and releases the provider's reference to the previous snapshot.
    /// </summary>
    /// <returns>The newly installed version number.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the provider has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no resource factory was configured or the factory returned <see langword="null"/>.
    /// </exception>
    long Reload();

    /// <summary>
    /// Invokes the configured resource factory, atomically installs the returned resource as the next version,
    /// releases the provider's reference to the previous snapshot, and returns a lease to the newly installed snapshot.
    /// </summary>
    /// <returns>
    /// An owned <see cref="VersionedResourceLease{TResource}"/> pinned to the newly installed snapshot that must be
    /// disposed by the caller.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the provider has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no resource factory was configured or the factory returned <see langword="null"/>.
    /// </exception>
    VersionedResourceLease<TResource> ReloadAndAcquire();

    /// <summary>
    /// Takes ownership of <paramref name="resource"/>, atomically installs it as the next version,
    /// and releases the provider's reference to the previous snapshot.
    /// </summary>
    /// <param name="resource">Replacement resource instance whose lifetime transfers to this provider.</param>
    /// <returns>The newly installed version number.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resource"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">
    /// Thrown when the provider has been disposed. Ownership semantics still apply: <paramref name="resource"/>
    /// is released immediately before throwing.
    /// </exception>
    long Swap(TResource resource);

    /// <summary>
    /// Takes ownership of <paramref name="resource"/>, atomically installs it as the next version,
    /// releases the provider's reference to the previous snapshot, and returns a lease to the newly installed snapshot.
    /// </summary>
    /// <param name="resource">Replacement resource instance whose lifetime transfers to this provider.</param>
    /// <returns>
    /// An owned <see cref="VersionedResourceLease{TResource}"/> pinned to the newly installed snapshot that must be
    /// disposed by the caller.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resource"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">
    /// Thrown when the provider has been disposed. Ownership semantics still apply: <paramref name="resource"/>
    /// is released immediately before throwing.
    /// </exception>
    VersionedResourceLease<TResource> SwapAndAcquire(TResource resource);
}
