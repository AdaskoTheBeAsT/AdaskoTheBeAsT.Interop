using System;
#if NET10_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using System.Security.AccessControl;
using System.Security.Principal;

namespace AdaskoTheBeAsT.Interop.Threading;

/// <summary>Explicit policies for synchronous, thread-affine named mutex execution.</summary>
#if NET10_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public sealed class MutexExecutionOptions
{
    /// <summary>Gets or sets a value indicating whether to use the machine-global namespace instead of the current session.</summary>
    public bool IsGlobal { get; set; }

    /// <summary>Gets or sets the acquisition budget. Defaults to an infinite wait.</summary>
    public TimeSpan Timeout { get; set; } = System.Threading.Timeout.InfiniteTimeSpan;

    /// <summary>
    /// Gets or sets the creation ACL. Null grants synchronization and release rights to the current user only.
    /// Existing ACLs are never changed. Supply an explicit ACL for cross-user sharing.
    /// </summary>
    public MutexSecurity? Security { get; set; }

    /// <summary>Gets or sets a value indicating whether abandonment throws before executing user code. Defaults to true.</summary>
    public bool FailOnAbandonedMutex { get; set; } = true;

    /// <summary>
    /// Creates a machine-global <see cref="MutexExecutionOptions"/> instance with a creation ACL
    /// granting <see cref="MutexRights.FullControl"/> to <see cref="WellKnownSidType.WorldSid"/> (Everyone).
    /// </summary>
    /// <param name="timeout">Acquisition timeout budget (or <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>).</param>
    /// <param name="failOnAbandonedMutex">
    /// Whether acquiring an abandoned mutex throws <see cref="System.Threading.AbandonedMutexException"/>
    /// before executing user code. Defaults to <see langword="false"/>.
    /// </param>
    /// <returns>A configured <see cref="MutexExecutionOptions"/> instance for cross-process synchronization.</returns>
    public static MutexExecutionOptions CreateGlobalWorldAccessible(
        TimeSpan timeout,
        bool failOnAbandonedMutex = false)
    {
        TimeoutValidation.Validate(timeout, nameof(timeout));

        var security = new MutexSecurity();
        security.AddAccessRule(
            new MutexAccessRule(
                new SecurityIdentifier(WellKnownSidType.WorldSid, domainSid: null),
                MutexRights.FullControl,
                AccessControlType.Allow));

        return new MutexExecutionOptions
        {
            IsGlobal = true,
            Timeout = timeout,
            Security = security,
            FailOnAbandonedMutex = failOnAbandonedMutex,
        };
    }
}
