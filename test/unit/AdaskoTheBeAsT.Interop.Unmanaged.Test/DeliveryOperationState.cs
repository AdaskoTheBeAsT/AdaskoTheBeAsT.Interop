using System.Threading;
using System.Threading.Tasks;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class DeliveryOperationState(string name)
{
    private int _managedOutcomeCount;
    private int _nativeDeliveryCount;

    public string Name { get; } = name;

    public TaskCompletionSource<int> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int ManagedOutcomeCount => Volatile.Read(ref _managedOutcomeCount);

    public int NativeDeliveryCount => Volatile.Read(ref _nativeDeliveryCount);

    public bool TryCompleteSuccess(int code)
    {
        Interlocked.Increment(ref _nativeDeliveryCount);
        if (Completion.TrySetResult(code))
        {
            Interlocked.Increment(ref _managedOutcomeCount);
            return true;
        }

        return false;
    }

    public bool TryCancel()
    {
        if (Completion.TrySetCanceled(Xunit.TestContext.Current.CancellationToken))
        {
            Interlocked.Increment(ref _managedOutcomeCount);
            return true;
        }

        return false;
    }
}
