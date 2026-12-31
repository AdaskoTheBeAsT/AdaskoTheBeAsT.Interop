namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// Provides immutable metadata about a newly installed version in a
/// <see cref="VersionedResourceProvider{TResource}"/>.
/// </summary>
public sealed class VersionedResourceChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VersionedResourceChangedEventArgs"/> class.
    /// </summary>
    /// <param name="version">Monotonically increasing positive version number of the installed resource.</param>
    /// <param name="loadedAtUtc">UTC timestamp when the resource version was installed.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="version"/> is less than or equal to zero.
    /// </exception>
    public VersionedResourceChangedEventArgs(
        long version,
        DateTimeOffset loadedAtUtc)
    {
        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(version),
                version,
                "Version must be greater than zero.");
        }

        Version = version;
        LoadedAtUtc = loadedAtUtc;
    }

    /// <summary>
    /// Gets the monotonically increasing version number of the newly installed resource.
    /// </summary>
    public long Version { get; }

    /// <summary>
    /// Gets the UTC timestamp when the resource version was installed.
    /// </summary>
    public DateTimeOffset LoadedAtUtc { get; }
}
