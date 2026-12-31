using System.Collections.Concurrent;
using AdaskoTheBeAsT.Interop.Execution;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

#pragma warning disable CA2000, IDISP001, IDISP004, IDISP013, VSTHRD003, AsyncFixer04

namespace AdaskoTheBeAsT.Interop.Execution.Hosting.Test;

public sealed class LeasedExecutionHostingTest
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void HostedLeasedOverloads_ShouldValidateNullArguments()
    {
        const IServiceCollection? nullServices = null;
        var services = new ServiceCollection();

        Action workerNullServices = () => nullServices!.AddExecutionWorkerHostedService<HostedTestSession, HostedTestLease>(
            static (_, _, _) => new HostedTestLease(1),
            static (_, lease, _, _) => new HostedTestSession(lease.Slot));
        Action workerNullAcquire = () => services.AddExecutionWorkerHostedService<HostedTestSession, HostedTestLease>(
            acquireLease: null!,
            createSession: static (_, lease, _, _) => new HostedTestSession(lease.Slot));
        Action workerNullCreate = () => services.AddExecutionWorkerHostedService<HostedTestSession, HostedTestLease>(
            acquireLease: static (_, _, _) => new HostedTestLease(1),
            createSession: null!);

        Action poolNullServices = () => nullServices!.AddExecutionWorkerPoolHostedService<HostedTestSession, HostedTestLease>(
            static (_, _, _) => new HostedTestLease(1),
            static (_, lease, _, _) => new HostedTestSession(lease.Slot));
        Action poolNullAcquire = () => services.AddExecutionWorkerPoolHostedService<HostedTestSession, HostedTestLease>(
            acquireLease: null!,
            createSession: static (_, lease, _, _) => new HostedTestSession(lease.Slot));
        Action poolNullCreate = () => services.AddExecutionWorkerPoolHostedService<HostedTestSession, HostedTestLease>(
            acquireLease: static (_, _, _) => new HostedTestLease(1),
            createSession: null!);

        workerNullServices.Should().Throw<ArgumentNullException>().WithParameterName(nameof(services));
        workerNullAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        workerNullCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");
        poolNullServices.Should().Throw<ArgumentNullException>().WithParameterName(nameof(services));
        poolNullAcquire.Should().Throw<ArgumentNullException>().WithParameterName("acquireLease");
        poolNullCreate.Should().Throw<ArgumentNullException>().WithParameterName("createSession");
    }

    [Fact]
    public async Task AddExecutionWorkerPoolHostedService_WithLease_ShouldStartExecuteAndDisposeLeasesOnStopAsync()
    {
        var disposedSlots = new ConcurrentBag<int>();
        var nextSlot = 0;

        var services = new ServiceCollection();
        services.AddExecutionWorkerPoolHostedService<HostedTestSession, HostedTestLease>(
            (_, _, _) => new HostedTestLease(Interlocked.Increment(ref nextSlot), slot => disposedSlots.Add(slot)),
            (_, lease, _, _) => new HostedTestSession(lease.Slot),
            (_, options) => ExecutionPoolConfiguration.ConfigureStaPool(
                options,
                new ExecutionStaPoolOptions
                {
                    Name = "HostedLeasedPool",
                    WorkerCount = 2,
                    QueueCapacity = 16,
                    MaxStackSize = 2 * 1024 * 1024,
                }));

        await using var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();
        hostedServices.Should().ContainSingle(s => s is ExecutionWorkerPoolHostedService<HostedTestSession>);

        foreach (var hs in hostedServices)
        {
            await hs.StartAsync(TestToken);
        }

        var dispatcher = provider.GetRequiredService<IExecutionDispatcher<HostedTestSession>>();
        var id = await dispatcher.ExecuteAsync(static (s, _) => s.SessionId, cancellationToken: TestToken);
        id.Should().BeOneOf(1, 2);

        foreach (var hs in hostedServices)
        {
            await hs.StopAsync(TestToken);
        }

        disposedSlots.Should().NotBeEmpty();
    }
}
