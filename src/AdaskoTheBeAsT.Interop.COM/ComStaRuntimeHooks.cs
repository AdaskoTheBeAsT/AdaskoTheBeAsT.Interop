using System;

namespace AdaskoTheBeAsT.Interop.COM;

internal sealed class ComStaRuntimeHooks(
    Func<bool> isCurrentThreadSta,
    Action ensureStaThreadWarmed,
    Func<int> initializeComSta,
    Action uninitializeCom,
    Func<Action> initializeOleWithFallbackSelection,
    Func<uint> getCurrentNativeThreadId)
{
    public Func<bool> IsCurrentThreadSta { get; } = isCurrentThreadSta;

    public Action EnsureStaThreadWarmed { get; } = ensureStaThreadWarmed;

    public Func<int> InitializeComSta { get; } = initializeComSta;

    public Action UninitializeCom { get; } = uninitializeCom;

    public Func<Action> InitializeOleWithFallbackSelection { get; } = initializeOleWithFallbackSelection;

    public Func<uint> GetCurrentNativeThreadId { get; } = getCurrentNativeThreadId;
}
