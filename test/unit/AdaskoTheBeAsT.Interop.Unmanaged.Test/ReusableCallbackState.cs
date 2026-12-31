namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

internal sealed class ReusableCallbackState
{
    public string? Tag { get; set; }

    public int ResetCount { get; private set; }

    public void Reset()
    {
        Tag = null;
        ResetCount++;
    }
}
