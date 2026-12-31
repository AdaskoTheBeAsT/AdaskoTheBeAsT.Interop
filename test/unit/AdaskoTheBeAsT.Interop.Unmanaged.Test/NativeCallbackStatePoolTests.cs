using System;
using System.Threading;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

public sealed class NativeCallbackStatePoolTests
{
    [Fact]
    public void RentAndReturn_ReusesSameInstanceOnSameThreadAndHandlesReentrantNesting()
    {
        var first = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        var initialResets = first.ResetCount;
        first.Tag = "tag-1";
        NativeCallbackStatePool<ReusableCallbackState>.Return(first, static s => s.Reset());

        var reused = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        reused.Should().BeSameAs(first);
        reused.Tag.Should().BeNull();
        reused.ResetCount.Should().Be(initialResets + 1);

        // Nested same-thread rent must allocate a distinct instance without aliasing
        var nested = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        nested.Should().NotBeSameAs(reused);

        NativeCallbackStatePool<ReusableCallbackState>.Return(nested, static s => s.Reset());
        NativeCallbackStatePool<ReusableCallbackState>.Return(reused, static s => s.Reset());

        // Single-slot cache retains the first returned instance cleanly
        var afterNesting = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        afterNesting.Should().BeSameAs(nested);
        NativeCallbackStatePool<ReusableCallbackState>.Return(afterNesting, static s => s.Reset());
    }

    [Fact]
    public void RentLease_ResetsOnDispose_IsIdempotent_AndDropsInstanceWhenResetThrows()
    {
        ReusableCallbackState captured;
        int initialResets;
        using (var lease = NativeCallbackStatePool<ReusableCallbackState>.RentLease(static s => s.Reset()))
        {
            lease.IsActive.Should().BeTrue();
            captured = lease.State;
            initialResets = captured.ResetCount;
            captured.Tag = "active";
            lease.Dispose();
            lease.IsActive.Should().BeFalse();

            // Repeat dispose must not invoke reset again
            lease.Dispose();
        }

        captured.Tag.Should().BeNull();
        captured.ResetCount.Should().Be(initialResets + 1);

        // Returning via a throwing reset must not poison the thread-local cache
        var poisoned = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        poisoned.Should().BeSameAs(captured);

        Action throwingReturn = () => NativeCallbackStatePool<ReusableCallbackState>.Return(
            poisoned,
            static _ => throw new InvalidOperationException("reset-failed"));
        throwingReturn.Should().Throw<InvalidOperationException>();

        var fresh = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        fresh.Should().NotBeSameAs(poisoned);
        NativeCallbackStatePool<ReusableCallbackState>.Return(fresh, static s => s.Reset());
    }

    [Fact]
    public void RentLease_ThrowsObjectDisposedExceptionWhenAccessedAfterDispose()
    {
        Action readDisposed = () =>
        {
            using var lease = NativeCallbackStatePool<ReusableCallbackState>.RentLease();
            lease.Dispose();
            _ = lease.State;
        };

        readDisposed.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void RentAndReturn_AreIsolatedPerThread()
    {
        var mainInstance = NativeCallbackStatePool<ReusableCallbackState>.Rent();
        NativeCallbackStatePool<ReusableCallbackState>.Return(mainInstance, static s => s.Reset());

        ReusableCallbackState? workerInstance = null;
        var thread = new Thread(() =>
        {
            workerInstance = NativeCallbackStatePool<ReusableCallbackState>.Rent();
            NativeCallbackStatePool<ReusableCallbackState>.Return(workerInstance, static s => s.Reset());
        });
        thread.Start();
        thread.Join();

        workerInstance.Should().NotBeNull();
        workerInstance.Should().NotBeSameAs(mainInstance);
    }
}
