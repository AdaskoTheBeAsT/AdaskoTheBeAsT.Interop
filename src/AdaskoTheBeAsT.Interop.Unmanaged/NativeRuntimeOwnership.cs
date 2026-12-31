using System;
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Coordinates exclusive process-wide ownership for a process-global native runtime that cannot safely be
/// initialized by multiple owners concurrently, supporting permanent poisoning when initialization or teardown fails.
/// </summary>
public sealed class NativeRuntimeOwnership
{
#if NET10_0_OR_GREATER
    private readonly Lock _syncRoot = new();
#else
    private readonly object _syncRoot = new();
#endif
    private object? _owner;
    private bool _poisoned;
    private Exception? _poisonCause;

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeRuntimeOwnership"/> class.
    /// </summary>
    /// <param name="runtimeName">
    /// Optional human-readable runtime name included in ownership and poison diagnostics.
    /// </param>
    public NativeRuntimeOwnership(string? runtimeName = null)
    {
        if (runtimeName is null)
        {
            RuntimeName = "native runtime";
        }
        else
        {
            var trimmed = runtimeName.Trim();
            RuntimeName = string.IsNullOrEmpty(trimmed) ? "native runtime" : trimmed;
        }
    }

    /// <summary>
    /// Gets the diagnostic name associated with this native runtime ownership gate.
    /// </summary>
    public string RuntimeName { get; }

    /// <summary>
    /// Gets a value indicating whether an owner currently holds this runtime.
    /// </summary>
    public bool IsOwned
    {
        get
        {
            lock (_syncRoot)
            {
                return _owner is not null;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether this runtime has been permanently poisoned.
    /// </summary>
    public bool IsPoisoned
    {
        get
        {
            lock (_syncRoot)
            {
                return _poisoned;
            }
        }
    }

    /// <summary>
    /// Gets the first exception recorded when this runtime was poisoned, if any.
    /// </summary>
    public Exception? PoisonCause
    {
        get
        {
            lock (_syncRoot)
            {
                return _poisonCause;
            }
        }
    }

    /// <summary>
    /// Acquires exclusive ownership for <paramref name="owner"/> (idempotent if <paramref name="owner"/> already holds ownership).
    /// </summary>
    /// <param name="owner">Non-null owner reference.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the runtime has been poisoned or is already owned by another owner.
    /// </exception>
    public void Acquire(object owner)
    {
        ThrowIfNull(owner, nameof(owner));

        lock (_syncRoot)
        {
            if (_poisoned)
            {
                throw new InvalidOperationException(
                    $"Native runtime '{RuntimeName}' is poisoned after a previous initialization or teardown failure. Restart the process before creating another owner.",
                    _poisonCause);
            }

            if (_owner is not null && !ReferenceEquals(_owner, owner))
            {
                throw new InvalidOperationException(
                    $"Only one '{RuntimeName}' native owner is supported per process. Share the existing owner.");
            }

            _owner = owner;
        }
    }

    /// <summary>
    /// Attempts to acquire exclusive ownership for <paramref name="owner"/> without throwing on contention or poisoning.
    /// </summary>
    /// <param name="owner">Non-null owner reference.</param>
    /// <returns>
    /// <see langword="true"/> when <paramref name="owner"/> acquired or already held ownership;
    /// <see langword="false"/> when the runtime is poisoned or held by another owner.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="owner"/> is <see langword="null"/>.</exception>
    public bool TryAcquire(object owner)
    {
        ThrowIfNull(owner, nameof(owner));

        lock (_syncRoot)
        {
            if (_poisoned)
            {
                return false;
            }

            if (_owner is not null && !ReferenceEquals(_owner, owner))
            {
                return false;
            }

            _owner = owner;
            return true;
        }
    }

    /// <summary>
    /// Acquires exclusive ownership for <paramref name="owner"/> and returns a disposable lease that releases it.
    /// </summary>
    /// <param name="owner">Non-null owner reference.</param>
    /// <returns>A disposable <see cref="NativeRuntimeOwnershipLease"/>.</returns>
    public NativeRuntimeOwnershipLease AcquireLease(object owner)
    {
        Acquire(owner);
        return new NativeRuntimeOwnershipLease(this, owner);
    }

    /// <summary>
    /// Determines whether <paramref name="owner"/> currently holds ownership of this runtime.
    /// </summary>
    /// <param name="owner">Candidate owner reference.</param>
    /// <returns><see langword="true"/> if <paramref name="owner"/> is the current owner; otherwise <see langword="false"/>.</returns>
    public bool IsOwnedBy(object? owner)
    {
        if (owner is null)
        {
            return false;
        }

        lock (_syncRoot)
        {
            return ReferenceEquals(_owner, owner);
        }
    }

    /// <summary>
    /// Releases ownership if currently held by <paramref name="owner"/>. Safe to call repeatedly or when not owned by <paramref name="owner"/>.
    /// </summary>
    /// <param name="owner">Owner reference releasing ownership.</param>
    public void Release(object owner)
    {
        ThrowIfNull(owner, nameof(owner));

        lock (_syncRoot)
        {
            if (ReferenceEquals(_owner, owner))
            {
                _owner = null;
            }
        }
    }

    /// <summary>
    /// Permanently marks this native runtime as poisoned so future <see cref="Acquire"/> calls fail fast.
    /// </summary>
    /// <param name="cause">Optional root-cause exception recorded if none was previously captured.</param>
    public void Poison(Exception? cause = null)
    {
        lock (_syncRoot)
        {
            _poisoned = true;
            if (_poisonCause is null && cause is not null)
            {
                _poisonCause = cause;
            }
        }
    }

    private static void ThrowIfNull(
        object? value,
        string paramName)
    {
#if NET10_0_OR_GREATER
#pragma warning disable S3236
        ArgumentNullException.ThrowIfNull(value, paramName);
#pragma warning restore S3236
#else
#pragma warning disable CA1510, RCS1256
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
#pragma warning restore CA1510, RCS1256
#endif
    }
}
