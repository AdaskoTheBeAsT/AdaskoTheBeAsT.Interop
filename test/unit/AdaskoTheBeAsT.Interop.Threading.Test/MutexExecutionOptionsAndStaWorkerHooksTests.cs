using System;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Threading.Test;

public class MutexExecutionOptionsAndStaWorkerHooksTests
{
    [Fact]
#if NET10_0_OR_GREATER
    [SupportedOSPlatform("windows")]
#endif
    public void CreateGlobalWorldAccessible_ConfiguresGlobalWorldFullControlAcl()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
#endif
        var options = MutexExecutionOptions.CreateGlobalWorldAccessible(
            TimeSpan.FromSeconds(11),
            failOnAbandonedMutex: false);

        options.IsGlobal.Should().BeTrue();
        options.Timeout.Should().Be(TimeSpan.FromSeconds(11));
        options.FailOnAbandonedMutex.Should().BeFalse();
        options.Security.Should().NotBeNull();

        var rules = options.Security.GetAccessRules(
            includeExplicit: true,
            includeInherited: false,
            typeof(SecurityIdentifier));
        rules.Count.Should().Be(1);
        var rule = rules[0].Should().BeOfType<MutexAccessRule>().Subject;
        rule.IdentityReference.Should().Be(new SecurityIdentifier(WellKnownSidType.WorldSid, domainSid: null));
        rule.MutexRights.Should().Be(MutexRights.FullControl);
        rule.AccessControlType.Should().Be(AccessControlType.Allow);
    }

    [Fact]
#if NET10_0_OR_GREATER
    [SupportedOSPlatform("windows")]
#endif
    public void CreateGlobalWorldAccessible_RejectsNegativeTimeout()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
#endif
        Action act = () => _ = MutexExecutionOptions.CreateGlobalWorldAccessible(TimeSpan.FromSeconds(-2));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void StaWorkerHooks_VerifyAndEnterScope_WorkOnStaThread()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
#endif
        var result = SingleThreadedApartmentTask.Run(
            () =>
            {
                StaWorkerHooks.VerifyManagedStaOnWindows(0);
                using var oleScope = StaWorkerHooks.EnterOleStaScopeOnWindows(0);
                oleScope.Should().NotBeNull();
                StaWorkerHooks.VerifyNativeStaOnWindows(0);

                using var staScope = StaWorkerHooks.EnterStaScopeOnWindows(1);
                staScope.Should().NotBeNull();
                return true;
            },
            cancellationToken: TestContext.Current.CancellationToken);

        result.Should().BeTrue();
    }

    [Fact]
    public void StaWorkerHooks_FactoriesReturnExpectedDelegates()
    {
        StaWorkerHooks.CreateStaVerifier(verifyNativeApartment: false)
            .Should().Be((Action<int>)StaWorkerHooks.VerifyManagedStaOnWindows);
        StaWorkerHooks.CreateStaVerifier(verifyNativeApartment: true)
            .Should().Be((Action<int>)StaWorkerHooks.VerifyNativeStaOnWindows);
        StaWorkerHooks.CreateScopeFactory(initializeOle: true)
            .Should().Be((Func<int, IDisposable?>)StaWorkerHooks.EnterOleStaScopeOnWindows);
        StaWorkerHooks.CreateScopeFactory(initializeOle: false)
            .Should().Be((Func<int, IDisposable?>)StaWorkerHooks.EnterStaScopeOnWindows);
    }

    [Fact]
    public void StaWorkerHooks_VerifyManagedStaOnWindows_ThrowsOnMtaThread()
    {
#if NET10_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
#endif
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                StaWorkerHooks.VerifyManagedStaOnWindows(0);
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
#if NET10_0_OR_GREATER
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.MTA);
        }
#else
        thread.SetApartmentState(ApartmentState.MTA);
#endif
        thread.Start();
        thread.Join();

        captured.Should().BeOfType<InvalidOperationException>();
    }
}
