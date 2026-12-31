using AdaskoTheBeAsT.Interop.Execution;
using AwesomeAssertions;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Execution.Hosting.Test;

public sealed class ExecutionHostingShutdownAndReentrancyTest
{
    [Fact]
    public void HostedServices_InvalidShutdownMode_ShouldThrowArgumentOutOfRangeException()
    {
        var workerMock = new Mock<IExecutionWorker<HostedTestSession>>(MockBehavior.Strict);
        var poolMock = new Mock<IExecutionWorkerPool<HostedTestSession>>(MockBehavior.Strict);

        Action badWorker = () => _ = new ExecutionWorkerHostedService<HostedTestSession>(workerMock.Object, (ExecutionShutdownMode)9);
        Action badPool = () => _ = new ExecutionWorkerPoolHostedService<HostedTestSession>(poolMock.Object, (ExecutionShutdownMode)9);

        badWorker.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("shutdownMode");
        badPool.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("shutdownMode");
    }

    [Theory]
    [InlineData(ExecutionShutdownMode.Drain)]
    [InlineData(ExecutionShutdownMode.CancelPending)]
    public async Task ExecutionWorkerHostedService_ExplicitShutdownMode_ShouldCallShutdownAsyncAsync(ExecutionShutdownMode mode)
    {
        using var cts = new CancellationTokenSource();
        var workerMock = new Mock<IExecutionWorker<HostedTestSession>>(MockBehavior.Strict);
        workerMock
            .Setup(w => w.ShutdownAsync(mode, cts.Token))
            .Returns(Task.CompletedTask);

        var service = new ExecutionWorkerHostedService<HostedTestSession>(workerMock.Object, mode);
        await service.StopAsync(cts.Token);

        workerMock.Verify(w => w.ShutdownAsync(mode, cts.Token), Times.Once);
    }

    [Theory]
    [InlineData(ExecutionShutdownMode.Drain)]
    [InlineData(ExecutionShutdownMode.CancelPending)]
    public async Task ExecutionWorkerPoolHostedService_ExplicitShutdownMode_ShouldCallShutdownAsyncAsync(ExecutionShutdownMode mode)
    {
        using var cts = new CancellationTokenSource();
        var poolMock = new Mock<IExecutionWorkerPool<HostedTestSession>>(MockBehavior.Strict);
        poolMock
            .Setup(p => p.ShutdownAsync(mode, cts.Token))
            .Returns(Task.CompletedTask);

        var service = new ExecutionWorkerPoolHostedService<HostedTestSession>(poolMock.Object, mode);
        await service.StopAsync(cts.Token);

        poolMock.Verify(p => p.ShutdownAsync(mode, cts.Token), Times.Once);
    }

    [Fact]
    public void ConfigureStaPool_PresetRejectReentrantCalls_ShouldApplyOnlyWhenSpecified()
    {
        var options = new ExecutionWorkerPoolOptions { RejectReentrantCalls = true };
        var presetWithoutOverride = new ExecutionStaPoolOptions
        {
            Name = "StaPool",
            WorkerCount = 2,
            QueueCapacity = 8,
        };

        ExecutionPoolConfiguration.ConfigureStaPool(options, presetWithoutOverride);
        options.RejectReentrantCalls.Should().BeTrue();

        var presetWithFalse = new ExecutionStaPoolOptions
        {
            Name = "StaPool",
            WorkerCount = 2,
            QueueCapacity = 8,
            RejectReentrantCalls = false,
        };

        ExecutionPoolConfiguration.ConfigureStaPool(options, presetWithFalse);
        options.RejectReentrantCalls.Should().BeFalse();
    }
}
