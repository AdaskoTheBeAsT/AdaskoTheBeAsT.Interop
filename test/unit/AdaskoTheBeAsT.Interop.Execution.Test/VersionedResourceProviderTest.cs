using System.Collections.Concurrent;
using AwesomeAssertions;
using Xunit;

#pragma warning disable CA2000, IDISP001, IDISP004, IDISP007, IDISP013, IDISP016, IDISP017, VSTHRD003, VSTHRD103, MA0042

namespace AdaskoTheBeAsT.Interop.Execution.Test;

public sealed class VersionedResourceProviderTest
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Constructors_And_EventArgs_ShouldValidateArguments()
    {
        Action nullFactory = () => _ = new VersionedResourceProvider<TrackedResource>((Func<TrackedResource>)null!);
        nullFactory.Should().Throw<ArgumentNullException>().WithParameterName("resourceFactory");

        Action nullInitial = () => _ = new VersionedResourceProvider<TrackedResource>((TrackedResource)null!);
        nullInitial.Should().Throw<ArgumentNullException>().WithParameterName("initialResource");

        Action zeroVersion = () => _ = new VersionedResourceChangedEventArgs(0, DateTimeOffset.UtcNow);
        zeroVersion.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("version");

        Action negativeVersion = () => _ = new VersionedResourceChangedEventArgs(-3, DateTimeOffset.UtcNow);
        negativeVersion.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("version");

        var timestamp = DateTimeOffset.UtcNow;
        var args = new VersionedResourceChangedEventArgs(5, timestamp);
        args.Version.Should().Be(5);
        args.LoadedAtUtc.Should().Be(timestamp);
    }

    [Fact]
    public void LazyFactoryProvider_ShouldLoadOnceOnFirstAcquireAndIncrementOnReload()
    {
        var created = new List<TrackedResource>();
        var events = new List<long>();

        using var provider = new VersionedResourceProvider<TrackedResource>(() =>
        {
            var r = new TrackedResource(created.Count + 1);
            created.Add(r);
            return r;
        });

        provider.ResourceChanged += (_, e) => events.Add(e.Version);

        provider.CurrentVersion.Should().Be(0);
        provider.HasResource.Should().BeFalse();
        provider.TryAcquire(out var beforeLoad).Should().BeFalse();
        beforeLoad.Should().BeNull();
        created.Should().BeEmpty();

        using (var lease1 = provider.Acquire())
        {
            lease1.Version.Should().Be(1);
            lease1.Resource.Id.Should().Be(1);
            lease1.IsDisposed.Should().BeFalse();
            provider.CurrentVersion.Should().Be(1);
            provider.HasResource.Should().BeTrue();

            using (var lease2 = provider.Acquire())
            {
                lease2.Version.Should().Be(1);
                lease2.Resource.Should().BeSameAs(lease1.Resource);
            }

            created.Should().ContainSingle();
            events.Should().Equal(1L);

            // Reload while lease1 is still held: v1 stays alive until lease1 disposes
            var v2 = provider.Reload();
            v2.Should().Be(2);
            provider.CurrentVersion.Should().Be(2);
            created[0].DisposedCount.Should().Be(0);

            using var leaseV2 = provider.Acquire();
            leaseV2.Version.Should().Be(2);
            leaseV2.Resource.Id.Should().Be(2);
        }

        // Now lease1 has been disposed -> v1 should be disposed deterministically, v2 still owned by provider
        created[0].DisposedCount.Should().Be(1);
        created[1].DisposedCount.Should().Be(0);
        events.Should().Equal(1L, 2L);
    }

    [Fact]
    public void EagerFactoryProvider_ShouldLoadImmediatelyOnConstruction()
    {
        var created = new List<TrackedResource>();
        using var provider = new VersionedResourceProvider<TrackedResource>(
            () =>
            {
                var r = new TrackedResource(created.Count + 1);
                created.Add(r);
                return r;
            },
            loadImmediately: true);

        created.Should().ContainSingle();
        provider.CurrentVersion.Should().Be(1);
        provider.HasResource.Should().BeTrue();
        provider.TryAcquire(out var lease).Should().BeTrue();
        using (lease)
        {
            lease!.Version.Should().Be(1);
            lease.Resource.Id.Should().Be(1);
        }
    }

    [Fact]
    public void ManualAndInitialProviders_ShouldSupportSwapAndRejectReloadWithoutFactory()
    {
        var r1 = new TrackedResource(10);
        var r2 = new TrackedResource(20);

        using (var manual = VersionedResourceProvider<TrackedResource>.CreateManual())
        {
            manual.CurrentVersion.Should().Be(0);
            manual.HasResource.Should().BeFalse();

            Action acquireEmpty = () => _ = manual.Acquire();
            acquireEmpty.Should().Throw<InvalidOperationException>();

            Action reloadManual = () => _ = manual.Reload();
            reloadManual.Should().Throw<InvalidOperationException>();

            Action swapNull = () => _ = manual.Swap(null!);
            swapNull.Should().Throw<ArgumentNullException>().WithParameterName("resource");

            manual.Swap(r1).Should().Be(1);
            manual.CurrentVersion.Should().Be(1);
            manual.HasResource.Should().BeTrue();

            manual.Swap(r2).Should().Be(2);
            r1.DisposedCount.Should().Be(1);
            r2.DisposedCount.Should().Be(0);
        }

        r2.DisposedCount.Should().Be(1);

        var initial = new TrackedResource(99);
        using (var withInitial = new VersionedResourceProvider<TrackedResource>(initial))
        {
            withInitial.CurrentVersion.Should().Be(1);
            using var lease = withInitial.Acquire();
            lease.Resource.Should().BeSameAs(initial);
        }

        initial.DisposedCount.Should().Be(1);
    }

    [Fact]
    public void TryAcquireIfChanged_ShouldSkipWhenUnchangedAndAcquireWhenChanged()
    {
        var r1 = new TrackedResource(1);
        var r2 = new TrackedResource(2);

        using var provider = new VersionedResourceProvider<TrackedResource>(r1);

        Action negative = () => _ = provider.TryAcquireIfChanged(-1, out _);
        negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("knownVersion");

        provider.TryAcquireIfChanged(0, out var lease1).Should().BeTrue();
        using (lease1)
        {
            lease1!.Version.Should().Be(1);
            lease1.Resource.Id.Should().Be(1);
        }

        // Steady-state unchanged fast path
        provider.TryAcquireIfChanged(1, out var unchanged).Should().BeFalse();
        unchanged.Should().BeNull();

        // After hot swap
        provider.Swap(r2).Should().Be(2);
        provider.TryAcquireIfChanged(1, out var lease2).Should().BeTrue();
        using (lease2)
        {
            lease2!.Version.Should().Be(2);
            lease2.Resource.Id.Should().Be(2);
        }

        provider.TryAcquireIfChanged(2, out var unchanged2).Should().BeFalse();
        unchanged2.Should().BeNull();
    }

    [Fact]
    public void ProviderDisposal_ShouldKeepLeasedSnapshotAliveUntilLeaseDisposes_AndDisposeRejectedSwaps()
    {
        var r1 = new TrackedResource(1);
        var provider = new VersionedResourceProvider<TrackedResource>(r1);
        var lease = provider.Acquire();

        provider.Dispose();
        provider.Dispose(); // idempotent

        provider.CurrentVersion.Should().Be(0);
        provider.HasResource.Should().BeFalse();
        provider.TryAcquire(out var afterDispose).Should().BeFalse();
        afterDispose.Should().BeNull();

        // Leased snapshot remains alive until lease is disposed
        r1.DisposedCount.Should().Be(0);
        lease.Version.Should().Be(1);
        lease.Resource.Id.Should().Be(1);

        lease.Dispose();
        lease.Dispose(); // idempotent
        lease.IsDisposed.Should().BeTrue();
        r1.DisposedCount.Should().Be(1);

        Action accessDisposedLease = () => _ = lease.Resource;
        accessDisposedLease.Should().Throw<ObjectDisposedException>();

        Action acquireDisposed = () => _ = provider.Acquire();
        acquireDisposed.Should().Throw<ObjectDisposedException>();

        Action tryChangedDisposed = () => _ = provider.TryAcquireIfChanged(1, out _);
        tryChangedDisposed.Should().Throw<ObjectDisposedException>();

        Action tryChangedZeroDisposed = () => _ = provider.TryAcquireIfChanged(0, out _);
        tryChangedZeroDisposed.Should().Throw<ObjectDisposedException>();

        // Swap on disposed provider immediately releases handed-off resource
        var rejected = new TrackedResource(77);
        Action swapDisposed = () => _ = provider.Swap(rejected);
        swapDisposed.Should().Throw<ObjectDisposedException>();
        rejected.DisposedCount.Should().Be(1);

        var rejectedAndAcquire = new TrackedResource(78);
        Action swapAndAcquireDisposed = () => _ = provider.SwapAndAcquire(rejectedAndAcquire);
        swapAndAcquireDisposed.Should().Throw<ObjectDisposedException>();
        rejectedAndAcquire.DisposedCount.Should().Be(1);
    }

    [Fact]
    public void ReloadAndAcquire_And_SwapAndAcquire_ShouldPinNewlyInstalledSnapshotAcrossSubsequentSwaps()
    {
        var nextId = 0;
        var created = new List<TrackedResource>();
        using var provider = new VersionedResourceProvider<TrackedResource>(() =>
        {
            var r = new TrackedResource(++nextId);
            created.Add(r);
            return r;
        });

        using (var reloadedLease = provider.ReloadAndAcquire())
        {
            reloadedLease.Version.Should().Be(1);
            reloadedLease.Resource.Id.Should().Be(1);
            reloadedLease.LoadedAtUtc.Should().NotBe(default);

            var swappedResource = new TrackedResource(99);
            using (var swappedLease = provider.SwapAndAcquire(swappedResource))
            {
                swappedLease.Version.Should().Be(2);
                swappedLease.Resource.Should().BeSameAs(swappedResource);

                // v1 is still pinned by reloadedLease even after v2 replaced it
                created[0].DisposedCount.Should().Be(0);
            }

            // v2 is still owned by provider
            swappedResource.DisposedCount.Should().Be(0);
        }

        // Now reloadedLease ended -> v1 disposed
        created[0].DisposedCount.Should().Be(1);

        Action swapAndAcquireNull = () => _ = provider.SwapAndAcquire(null!);
        swapAndAcquireNull.Should().Throw<ArgumentNullException>().WithParameterName("resource");

        using var manual = VersionedResourceProvider<TrackedResource>.CreateManual();
        Action reloadManual = () => _ = manual.ReloadAndAcquire();
        reloadManual.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CustomReleaseCallback_AndNonDisposableResources_ShouldWorkCorrectly()
    {
        var releasedIds = new List<int>();
        using (var customProvider = new VersionedResourceProvider<TrackedResource>(
            new TrackedResource(1),
            r => releasedIds.Add(r.Id)))
        {
            customProvider.Swap(new TrackedResource(2));
            releasedIds.Should().Equal(1);
        }

        releasedIds.Should().Equal(1, 2);

        // Non-IDisposable plain resource with default release callback
        using var plainProvider = new VersionedResourceProvider<string>("v1");
        plainProvider.Swap("v2").Should().Be(2);
        using var lease = plainProvider.Acquire();
        lease.Resource.Should().Be("v2");
    }

    [Fact]
    public void FactoryFailures_AndThrowingEventHandler_ShouldNeverLeakResourcesOrCorruptState()
    {
        var attempt = 0;
        var created = new List<TrackedResource>();
        using var provider = new VersionedResourceProvider<TrackedResource>(() =>
        {
            attempt++;
            if (attempt == 2)
            {
                throw new InvalidOperationException("Simulated reload failure.");
            }

            if (attempt == 3)
            {
                return null!;
            }

            var res = new TrackedResource(attempt);
            created.Add(res);
            return res;
        });

        using (var lease = provider.Acquire())
        {
            lease.Version.Should().Be(1);
        }

        Action failingReload = () => _ = provider.Reload();
        failingReload.Should().Throw<InvalidOperationException>().WithMessage("*Simulated reload failure*");
        provider.CurrentVersion.Should().Be(1);
        created[0].DisposedCount.Should().Be(0);

        Action nullFactoryReturn = () => _ = provider.Reload();
        nullFactoryReturn.Should().Throw<InvalidOperationException>().WithMessage("*null*");
        provider.CurrentVersion.Should().Be(1);
        created[0].DisposedCount.Should().Be(0);

        // Throwing event subscriber during lazy Acquire must NOT leak the newly acquired lease ref-count
        var leakedCandidate = new TrackedResource(500);
        using (var eventThrowProvider = new VersionedResourceProvider<TrackedResource>(() => leakedCandidate))
        {
            eventThrowProvider.ResourceChanged += (_, _) => throw new InvalidOperationException("Subscriber failure.");
            Action lazyAcquire = () => _ = eventThrowProvider.Acquire();
            lazyAcquire.Should().Throw<InvalidOperationException>().WithMessage("*Subscriber failure*");
        }

        // If the lease had leaked, disposing eventThrowProvider would leave refCount == 1 and leakedCandidate undisposed!
        leakedCandidate.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task ConcurrentDisposeDuringSlowFactory_ShouldReleaseNewlyCreatedResourceImmediatelyAsync()
    {
        using var enteredFactory = new ManualResetEventSlim(initialState: false);
        using var allowFactoryFinish = new ManualResetEventSlim(initialState: false);
        var created = new TrackedResource(42);

        var provider = new VersionedResourceProvider<TrackedResource>(() =>
        {
            enteredFactory.Set();
            allowFactoryFinish.Wait(TimeSpan.FromSeconds(5), TestToken);
            return created;
        });

        var reloadTask = Task.Run(() => provider.Reload(), TestToken);
        enteredFactory.Wait(TimeSpan.FromSeconds(5), TestToken).Should().BeTrue();

        provider.Dispose();
        allowFactoryFinish.Set();

        Func<Task> awaitReload = async () => _ = await reloadTask;
        await awaitReload.Should().ThrowAsync<ObjectDisposedException>();
        created.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecutionWorkerPool_WithVersionedResourceProvider_ShouldRefreshSessionsAcrossHotSwapsWithoutLeaksAsync()
    {
        var allCreated = new ConcurrentBag<TrackedResource>();
        var nextId = 0;

        using var provider = new VersionedResourceProvider<TrackedResource>(() =>
        {
            var r = new TrackedResource(Interlocked.Increment(ref nextId));
            allCreated.Add(r);
            return r;
        });

        var sessionFactory = new DelegateExecutionSessionFactory<RefreshingSession>(
            _ => new RefreshingSession(provider));

        await using (var pool = new ExecutionWorkerPool<RefreshingSession>(
            sessionFactory,
            new ExecutionWorkerPoolOptions(workerCount: 2)
            {
                SchedulingStrategy = SchedulingStrategy.RoundRobin,
            }))
        {
            var initialIds = await Task.WhenAll(
                pool.ExecuteAsync(static (s, _) => s.ReadResourceId(), cancellationToken: TestToken),
                pool.ExecuteAsync(static (s, _) => s.ReadResourceId(), cancellationToken: TestToken));
            initialIds.Should().AllBeEquivalentTo(1);

            for (var i = 0; i < 5; i++)
            {
                var nextVersion = provider.Reload();
                var results = await Task.WhenAll(
                    Enumerable.Range(0, 8)
                        .Select(_ => pool.ExecuteAsync(static (s, _) => s.ReadResourceId(), cancellationToken: TestToken)));
                results.Should().AllBeEquivalentTo((int)nextVersion);
            }
        }

        provider.Dispose();

        allCreated.Should().HaveCount(6);
        foreach (var resource in allCreated)
        {
            resource.DisposedCount.Should().Be(1);
        }
    }

    private sealed class TrackedResource(int id) : IDisposable
    {
        private int _disposedCount;

        public int Id { get; } = id;

        public int DisposedCount => Volatile.Read(ref _disposedCount);

        public void EnsureAlive()
        {
#if NET10_0_OR_GREATER
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposedCount) != 0, this);
#else
            if (Volatile.Read(ref _disposedCount) != 0)
            {
                throw new ObjectDisposedException(nameof(TrackedResource));
            }
#endif
        }

        public void Dispose() => Interlocked.Increment(ref _disposedCount);
    }

    private sealed class RefreshingSession : IDisposable
    {
        private readonly IVersionedResourceProvider<TrackedResource> _provider;
        private VersionedResourceLease<TrackedResource> _lease;
        private long _loadedVersion;

        public RefreshingSession(IVersionedResourceProvider<TrackedResource> provider)
        {
            _provider = provider;
            _lease = provider.Acquire();
            _loadedVersion = _lease.Version;
        }

        public int ReadResourceId()
        {
            if (_provider.TryAcquireIfChanged(_loadedVersion, out var nextLease))
            {
                var previous = _lease;
                _lease = nextLease;
                _loadedVersion = nextLease.Version;
                previous.Dispose();
            }

            _lease.Resource.EnsureAlive();
            return _lease.Resource.Id;
        }

        public void Dispose() => _lease.Dispose();
    }
}
