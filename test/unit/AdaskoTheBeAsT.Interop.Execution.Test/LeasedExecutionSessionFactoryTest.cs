using System.Collections.Concurrent;
using System.Globalization;
using AwesomeAssertions;
using Xunit;

#pragma warning disable CA2000, IDISP001, IDISP004, IDISP013, VSTHRD003, AsyncFixer04

namespace AdaskoTheBeAsT.Interop.Execution.Test;

public sealed class LeasedExecutionSessionFactoryTest
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Constructors_And_DisposeSession_ShouldValidateNullArguments()
    {
        Action nullSimpleAcquire = () => _ = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            acquireLease: (Func<CancellationToken, TrackedTestLease>)null!,
            createSession: static (_, _) => new object());
        Action nullSimpleCreate = () => _ = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            acquireLease: static _ => new TrackedTestLease(0),
            createSession: (Func<TrackedTestLease, CancellationToken, object>)null!);
        Action nullCtxAcquire = () => _ = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            acquireLease: (Func<SessionLifecycleContext, CancellationToken, TrackedTestLease>)null!,
            createSession: static (_, _, _) => new object());
        Action nullCtxCreate = () => _ = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            acquireLease: static (_, _) => new TrackedTestLease(0),
            createSession: (Func<TrackedTestLease, SessionLifecycleContext, CancellationToken, object>)null!);

        nullSimpleAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        nullSimpleCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");
        nullCtxAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        nullCtxCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");

        var factory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            static _ => new TrackedTestLease(0),
            static (_, _) => new object());
        Action nullDispose = () => factory.DisposeSession(null!, default);
        nullDispose.Should().Throw<ArgumentNullException>().WithParameterName("session");
    }

    [Fact]
    public void CreateSession_ShouldRollBackLeaseOnFailureNullOrDuplicateSession()
    {
        var leaseOnThrow = new TrackedTestLease(1);
        var throwingFactory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            _ => leaseOnThrow,
            (_, _) => throw new InvalidOperationException("create boom"));
        Action createThrows = () => _ = throwingFactory.CreateSession(default, CancellationToken.None);
        createThrows.Should().Throw<InvalidOperationException>().WithMessage("create boom");
        leaseOnThrow.DisposedCount.Should().Be(1);

        var leaseOnNull = new TrackedTestLease(2);
        var nullSessionFactory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            _ => leaseOnNull,
            (_, _) => null!);
        Action createNull = () => _ = nullSessionFactory.CreateSession(default, CancellationToken.None);
        createNull.Should().Throw<InvalidOperationException>();
        leaseOnNull.DisposedCount.Should().Be(1);

        var sharedSession = new object();
        var lease1 = new TrackedTestLease(10);
        var lease2 = new TrackedTestLease(11);
        var call = 0;
        var dupFactory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            _ => Interlocked.Increment(ref call) == 1 ? lease1 : lease2,
            (_, _) => sharedSession);

        dupFactory.CreateSession(default, CancellationToken.None).Should().BeSameAs(sharedSession);
        Action createDup = () => _ = dupFactory.CreateSession(default, CancellationToken.None);
        createDup.Should().Throw<InvalidOperationException>();
        lease1.DisposedCount.Should().Be(0);
        lease2.DisposedCount.Should().Be(1);

        dupFactory.DisposeSession(sharedSession, default);
        lease1.DisposedCount.Should().Be(1);
    }

    [Fact]
    public void DisposeSession_ShouldDisposeSessionBeforeLeaseAndAlwaysDisposeLeaseWhenSessionThrows()
    {
        var order = new List<string>();
        var lease = new TrackedTestLease(5, _ => order.Add("lease.dispose"));
        var factory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            _ => lease,
            (_, _) => new object(),
            _ => order.Add("session.dispose"));

        var session = factory.CreateSession(default, CancellationToken.None);
        factory.DisposeSession(session, default);
        order.Should().Equal("session.dispose", "lease.dispose");

        var leaseWhenSessionThrows = new TrackedTestLease(6);
        var throwingDisposeFactory = new LeasedExecutionSessionFactory<object, TrackedTestLease>(
            _ => leaseWhenSessionThrows,
            (_, _) => new object(),
            _ => throw new InvalidOperationException("dispose boom"));
        var session2 = throwingDisposeFactory.CreateSession(default, CancellationToken.None);
        Action disposeThrows = () => throwingDisposeFactory.DisposeSession(session2, default);
        disposeThrows.Should().Throw<InvalidOperationException>().WithMessage("dispose boom");
        leaseWhenSessionThrows.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task Pool_WithLeasedExecutionSessionFactory_ShouldAcquireAndReleaseLeasesAcrossRecyclesAsync()
    {
        var activeSlots = new ConcurrentDictionary<int, int>();
        var nextSlot = 0;
        var disposedCount = 0;

        var factory = new LeasedExecutionSessionFactory<string, TrackedTestLease>(
            (_, _) =>
            {
                var slot = Interlocked.Increment(ref nextSlot);
                activeSlots[slot] = 1;
                return new TrackedTestLease(slot, s =>
                {
                    _ = activeSlots.TryRemove(s, out _);
                    Interlocked.Increment(ref disposedCount);
                });
            },
            (lease, ctx, _) => $"w{ctx.WorkerIndex.ToString(CultureInfo.InvariantCulture)}-s{lease.SlotIndex.ToString(CultureInfo.InvariantCulture)}");

        await using (var pool = new ExecutionWorkerPool<string>(
            factory,
            new ExecutionWorkerPoolOptions
            {
                WorkerCount = 2,
                MaxOperationsPerSession = 1,
                Name = "LeasedPoolTest",
            }))
        {
            var tasks = new Task<string>[6];
            for (var i = 0; i < tasks.Length; i++)
            {
                tasks[i] = pool.ExecuteAsync(static (session, _) => session, cancellationToken: TestToken);
            }

            var results = await Task.WhenAll(tasks);
            results.Should().OnlyContain(r => r.Length > 0 && r[0] == 'w');
        }

        activeSlots.Should().BeEmpty();
        disposedCount.Should().Be(nextSlot);
        nextSlot.Should().BeGreaterThanOrEqualTo(6);
    }
}
