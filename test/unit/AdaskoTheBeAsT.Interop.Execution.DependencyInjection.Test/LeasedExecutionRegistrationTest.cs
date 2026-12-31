using System.Collections.Concurrent;
using AdaskoTheBeAsT.Interop.Execution;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

#pragma warning disable CA2000, IDISP001, IDISP004, IDISP013, VSTHRD003, AsyncFixer04

namespace AdaskoTheBeAsT.Interop.Execution.DependencyInjection.Test;

public sealed class LeasedExecutionRegistrationTest
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void LeasedOverloads_ShouldValidateNullArguments()
    {
        const IServiceCollection? nullServices = null;
        var services = new ServiceCollection();

        Action workerNullServices = () => nullServices!.AddExecutionWorker<DiTestSession, DiTestLease>(
            static (_, _, _) => new DiTestLease(1),
            static (_, lease, _, _) => new DiTestSession(lease.Slot));
        Action workerNullAcquire = () => services.AddExecutionWorker<DiTestSession, DiTestLease>(
            acquireLease: null!,
            createSession: static (_, lease, _, _) => new DiTestSession(lease.Slot));
        Action workerNullCreate = () => services.AddExecutionWorker<DiTestSession, DiTestLease>(
            acquireLease: static (_, _, _) => new DiTestLease(1),
            createSession: null!);

        Action poolNullServices = () => nullServices!.AddExecutionWorkerPool<DiTestSession, DiTestLease>(
            static (_, _, _) => new DiTestLease(1),
            static (_, lease, _, _) => new DiTestSession(lease.Slot));
        Action poolNullAcquire = () => services.AddExecutionWorkerPool<DiTestSession, DiTestLease>(
            acquireLease: null!,
            createSession: static (_, lease, _, _) => new DiTestSession(lease.Slot));
        Action poolNullCreate = () => services.AddExecutionWorkerPool<DiTestSession, DiTestLease>(
            acquireLease: static (_, _, _) => new DiTestLease(1),
            createSession: null!);

        workerNullServices.Should().Throw<ArgumentNullException>().WithParameterName(nameof(services));
        workerNullAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        workerNullCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");
        poolNullServices.Should().Throw<ArgumentNullException>().WithParameterName(nameof(services));
        poolNullAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        poolNullCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");
    }

    [Fact]
    public async Task AddExecutionWorker_And_Pool_WithLease_ShouldAcquireExecuteAndDisposeLeasesAsync()
    {
        var workerDisposed = new ConcurrentBag<int>();
        var poolDisposed = new ConcurrentBag<int>();
        var nextPoolSlot = 0;

        var services = new ServiceCollection();
        services.AddExecutionWorker<DiTestSession, DiTestLease>(
            (_, _, _) => new DiTestLease(42, slot => workerDisposed.Add(slot)),
            (_, lease, _, _) => new DiTestSession(lease.Slot),
            (_, options) => options.Name = "LeasedDiWorker");
        services.AddExecutionWorkerPool<DiSecondTestSession, DiTestLease>(
            (_, _, _) => new DiTestLease(Interlocked.Increment(ref nextPoolSlot), slot => poolDisposed.Add(slot)),
            (_, lease, _, _) => new DiSecondTestSession(lease.Slot),
            (_, options) =>
            {
                options.Name = "LeasedDiPool";
                options.WorkerCount = 2;
            });

        await using (var provider = services.BuildServiceProvider())
        {
            var worker = provider.GetRequiredService<IExecutionWorker<DiTestSession>>();
            var pool = provider.GetRequiredService<IExecutionWorkerPool<DiSecondTestSession>>();

            var workerVal = await worker.ExecuteAsync(static (s, _) => s.SessionId, cancellationToken: TestToken);
            workerVal.Should().Be(42);

            var poolVal1 = await pool.ExecuteAsync(static (s, _) => s.SessionId, cancellationToken: TestToken);
            var poolVal2 = await pool.ExecuteAsync(static (s, _) => s.SessionId, cancellationToken: TestToken);
            poolVal1.Should().BeOneOf(1, 2);
            poolVal2.Should().BeOneOf(1, 2);
        }

        workerDisposed.Should().Contain(42);
        poolDisposed.Should().NotBeEmpty();
    }
}
