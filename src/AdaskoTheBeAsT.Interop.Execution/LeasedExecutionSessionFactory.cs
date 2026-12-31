using System.Collections.Concurrent;

namespace AdaskoTheBeAsT.Interop.Execution;

/// <summary>
/// <see cref="ContextualExecutionSessionFactory{TSession}"/> that pairs each created
/// <typeparamref name="TSession"/> with an owned <typeparamref name="TLease"/> resource
/// (such as a worker slot or isolated directory lease), rolling back lease acquisition on
/// creation failure and always disposing the lease after session teardown.
/// </summary>
/// <typeparam name="TSession">The session type exposed to submitted work items.</typeparam>
/// <typeparam name="TLease">The disposable lease resource paired with each live session.</typeparam>
public sealed class LeasedExecutionSessionFactory<TSession, TLease> : ContextualExecutionSessionFactory<TSession>
    where TSession : class
    where TLease : class, IDisposable
{
    private readonly Func<SessionLifecycleContext, CancellationToken, TLease> _acquireLease;
    private readonly Func<TLease, SessionLifecycleContext, CancellationToken, TSession> _createSession;
    private readonly Action<TSession, SessionLifecycleContext>? _disposeSession;
    private readonly ConcurrentDictionary<TSession, TLease> _leases = new(ObjectReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="LeasedExecutionSessionFactory{TSession, TLease}"/> class
    /// using non-contextual lease acquisition, session creation, and optional disposal delegates.
    /// </summary>
    /// <param name="acquireLease">Delegate invoked on the dedicated worker thread to acquire a lease.</param>
    /// <param name="createSession">Delegate invoked on the dedicated worker thread with the acquired lease to create a session.</param>
    /// <param name="disposeSession">
    /// Optional delegate invoked on the dedicated worker thread to dispose a session before releasing its lease.
    /// When <see langword="null"/>, <see cref="IDisposable.Dispose"/> is called if
    /// <typeparamref name="TSession"/> implements <see cref="IDisposable"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="acquireLease"/> or <paramref name="createSession"/> is <see langword="null"/>.
    /// </exception>
    public LeasedExecutionSessionFactory(
        Func<CancellationToken, TLease> acquireLease,
        Func<TLease, CancellationToken, TSession> createSession,
        Action<TSession>? disposeSession = null)
    {
        ThrowIfNull(acquireLease, nameof(acquireLease));
        ThrowIfNull(createSession, nameof(createSession));

        var acquire = acquireLease;
        var create = createSession;
        var dispose = disposeSession;
        _acquireLease = (_, cancellationToken) => acquire(cancellationToken);
        _createSession = (lease, _, cancellationToken) => create(lease, cancellationToken);
        _disposeSession = dispose is null ? null : (session, _) => dispose(session);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LeasedExecutionSessionFactory{TSession, TLease}"/> class
    /// using contextual lease acquisition, session creation, and optional disposal delegates.
    /// </summary>
    /// <param name="acquireLease">
    /// Delegate invoked on the dedicated worker thread with the worker's <see cref="SessionLifecycleContext"/>
    /// to acquire a lease.
    /// </param>
    /// <param name="createSession">
    /// Delegate invoked on the dedicated worker thread with the acquired lease and
    /// <see cref="SessionLifecycleContext"/> to create a session.
    /// </param>
    /// <param name="disposeSession">
    /// Optional delegate invoked on the dedicated worker thread with the matching
    /// <see cref="SessionLifecycleContext"/> to dispose a session before releasing its lease.
    /// When <see langword="null"/>, <see cref="IDisposable.Dispose"/> is called if
    /// <typeparamref name="TSession"/> implements <see cref="IDisposable"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="acquireLease"/> or <paramref name="createSession"/> is <see langword="null"/>.
    /// </exception>
    public LeasedExecutionSessionFactory(
        Func<SessionLifecycleContext, CancellationToken, TLease> acquireLease,
        Func<TLease, SessionLifecycleContext, CancellationToken, TSession> createSession,
        Action<TSession, SessionLifecycleContext>? disposeSession = null)
    {
        ThrowIfNull(acquireLease, nameof(acquireLease));
        ThrowIfNull(createSession, nameof(createSession));

        _acquireLease = acquireLease;
        _createSession = createSession;
        _disposeSession = disposeSession;
    }

    /// <inheritdoc />
    public override TSession CreateSession(SessionLifecycleContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

#pragma warning disable IDISP001 // Lease ownership transfers into _leases on success and is rolled back in catch.
        var lease = _acquireLease(context, cancellationToken)
            ?? throw new InvalidOperationException("The lease acquisition delegate returned null.");
#pragma warning restore IDISP001

        try
        {
            var session = _createSession(lease, context, cancellationToken)
                ?? throw new InvalidOperationException("The session creation delegate returned null.");

            if (!_leases.TryAdd(session, lease))
            {
                throw new InvalidOperationException(
                    "The session creation delegate returned a session instance that is already tracked by an active lease.");
            }

            return session;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public override void DisposeSession(TSession session, SessionLifecycleContext context)
    {
        ThrowIfNull(session, nameof(session));

        _ = _leases.TryRemove(session, out var lease);
        try
        {
            if (_disposeSession is not null)
            {
                _disposeSession(session, context);
            }
            else
            {
                // IDISP007 disabled: session ownership belongs to ExecutionWorker, which
                // delegates lifecycle teardown exclusively through DisposeSession.
#pragma warning disable IDISP007
                (session as IDisposable)?.Dispose();
#pragma warning restore IDISP007
            }
        }
        finally
        {
#pragma warning disable IDISP007 // Lease was acquired by this factory in CreateSession and detached above.
            lease?.Dispose();
#pragma warning restore IDISP007
        }
    }

    private static void ThrowIfNull(object? value, string paramName)
    {
#if NET8_0_OR_GREATER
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
