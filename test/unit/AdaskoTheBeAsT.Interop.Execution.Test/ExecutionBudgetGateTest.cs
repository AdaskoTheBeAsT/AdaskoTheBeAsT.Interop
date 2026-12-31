using AwesomeAssertions;
using Xunit;

// Tests intentionally test rejected Try* out leases (null on failure) and explicit double-Dispose idempotency.
#pragma warning disable IDISP016, IDISP017, CA2000

namespace AdaskoTheBeAsT.Interop.Execution.Test;

public sealed class ExecutionBudgetGateTest
{
    [Theory]
    [InlineData(-1, 0L, 0L, "maxConcurrentOperations")]
    [InlineData(0, -1L, 0L, "maxTotalBytes")]
    [InlineData(0, 0L, -1L, "maxBytesPerReservation")]
    [InlineData(1, 100L, 101L, "maxBytesPerReservation")]
    public void Constructor_ShouldRejectInvalidLimits(
        int maxConcurrentOperations,
        long maxTotalBytes,
        long maxBytesPerReservation,
        string expectedParamName)
    {
        Action act = () => _ = new ExecutionBudgetGate(maxConcurrentOperations, maxTotalBytes, maxBytesPerReservation);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(expectedParamName);
    }

    [Fact]
    public void TryAcquireSlot_ShouldEnforceCapAndBeIdempotentOnDispose()
    {
        var gate = new ExecutionBudgetGate(maxConcurrentOperations: 2);

        gate.TryAcquireSlot(out var lease1).Should().BeTrue();
        gate.TryAcquireSlot(out var lease2).Should().BeTrue();
        gate.TryAcquireSlot(out var rejected).Should().BeFalse();
        rejected.Should().BeNull();

        lease1!.HoldsSlot.Should().BeTrue();
        lease1.ReservedBytes.Should().Be(0);
        lease1.IsDisposed.Should().BeFalse();
        gate.ActiveOperations.Should().Be(2);

        // Double dispose must only release once.
        lease1.Dispose();
        lease1.Dispose();
        lease1.IsDisposed.Should().BeTrue();
        gate.ActiveOperations.Should().Be(1);

        gate.TryAcquireSlot(out var lease3).Should().BeTrue();
        gate.ActiveOperations.Should().Be(2);

        lease2!.Dispose();
        lease3!.Dispose();
        gate.ActiveOperations.Should().Be(0);
    }

    [Fact]
    public void TryReserveBytes_ShouldEnforcePerReservationTotalAndOverflowLimits()
    {
        var gate = new ExecutionBudgetGate(maxTotalBytes: 100, maxBytesPerReservation: 60);

        Action negative = () => _ = gate.TryReserveBytes(-1, out _);
        negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("bytes");

        // Zero-byte reservation succeeds.
        gate.TryReserveBytes(0, out var zeroLease).Should().BeTrue();
        zeroLease!.HoldsSlot.Should().BeFalse();
        zeroLease.ReservedBytes.Should().Be(0);
        zeroLease.Dispose();

        // Exceeds per-reservation cap (60).
        gate.TryReserveBytes(61, out var tooBig).Should().BeFalse();
        tooBig.Should().BeNull();

        // Fits within per-reservation and total caps.
        gate.TryReserveBytes(60, out var first).Should().BeTrue();
        gate.TryReserveBytes(41, out var exceedsTotal).Should().BeFalse();
        exceedsTotal.Should().BeNull();
        gate.TryReserveBytes(40, out var second).Should().BeTrue();

        var snapshot = gate.GetSnapshot();
        snapshot.ActiveOperations.Should().Be(0);
        snapshot.ReservedBytes.Should().Be(100);
        snapshot.MaxTotalBytes.Should().Be(100);
        snapshot.MaxBytesPerReservation.Should().Be(60);

        // Double dispose must not underflow ReservedBytes.
        first!.Dispose();
        first.Dispose();
        gate.ReservedBytes.Should().Be(40);

        second!.Dispose();
        gate.ReservedBytes.Should().Be(0);
    }

    [Fact]
    public void TryReserveBytes_UnlimitedTotal_ShouldGuardAgainstInt64Overflow()
    {
        var gate = new ExecutionBudgetGate();
        gate.TryReserveBytes(long.MaxValue - 10, out var huge).Should().BeTrue();
        gate.TryReserveBytes(11, out var overflow).Should().BeFalse();
        overflow.Should().BeNull();
        gate.TryReserveBytes(10, out var exact).Should().BeTrue();

        huge!.Dispose();
        exact!.Dispose();
        gate.ReservedBytes.Should().Be(0);
    }

    [Fact]
    public void TryAcquire_ShouldBeAtomicWhenEitherLimitFails()
    {
        var gate = new ExecutionBudgetGate(maxConcurrentOperations: 2, maxTotalBytes: 100, maxBytesPerReservation: 80);

        Action negative = () => _ = gate.TryAcquire(-5, out _);
        negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("bytes");

        // Fails per-reservation cap: must not leak slot.
        gate.TryAcquire(81, out var overCap).Should().BeFalse();
        overCap.Should().BeNull();
        gate.ActiveOperations.Should().Be(0);
        gate.ReservedBytes.Should().Be(0);

        gate.TryAcquire(70, out var first).Should().BeTrue();
        first!.HoldsSlot.Should().BeTrue();
        first.ReservedBytes.Should().Be(70);

        // Fails total byte budget (70 + 40 > 100): must not leak slot.
        gate.TryAcquire(40, out var overBytes).Should().BeFalse();
        overBytes.Should().BeNull();
        gate.ActiveOperations.Should().Be(1);
        gate.ReservedBytes.Should().Be(70);

        gate.TryAcquire(20, out var second).Should().BeTrue();
        gate.ActiveOperations.Should().Be(2);
        gate.ReservedBytes.Should().Be(90);

        // Fails concurrency cap (2/2): must not leak bytes.
        gate.TryAcquire(5, out var overSlots).Should().BeFalse();
        overSlots.Should().BeNull();
        gate.ActiveOperations.Should().Be(2);
        gate.ReservedBytes.Should().Be(90);

        first.Dispose();
        second!.Dispose();
        gate.ActiveOperations.Should().Be(0);
        gate.ReservedBytes.Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentAcquireAndRelease_ShouldReturnToZeroWithoutDriftAsync()
    {
        var gate = new ExecutionBudgetGate(maxConcurrentOperations: 4, maxTotalBytes: 1000, maxBytesPerReservation: 500);
        var tasks = new Task[16];

        for (var i = 0; i < tasks.Length; i++)
        {
            var workerId = i;
            tasks[i] = Task.Run(
                () =>
                {
                    for (var iteration = 0; iteration < 200; iteration++)
                    {
                        var bytes = ((workerId + iteration) % 5) * 100L;
                        if (gate.TryAcquire(bytes, out var lease))
                        {
                            using (lease)
                            {
                                var snapshot = gate.GetSnapshot();
                                snapshot.ActiveOperations.Should().BeInRange(1, 4);
                                snapshot.ReservedBytes.Should().BeInRange(0, 1000);
                            }
                        }
                    }
                },
                CancellationToken.None);
        }

        await Task.WhenAll(tasks);

        gate.ActiveOperations.Should().Be(0);
        gate.ReservedBytes.Should().Be(0);
    }
}
