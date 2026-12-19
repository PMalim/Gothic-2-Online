namespace GothicOnline.Cef;

internal sealed class PendingRequest
{
    private bool cancelling;
    private bool complete;
    internal CancellationTokenSource Source { get; } = new();
    internal ServerTimer? Timer { get; set; }

    internal void Cancel()
    {
        Timer?.Cancel();
        cancelling = true;
        try { Source.Cancel(); }
        finally
        {
            cancelling = false;
            if (complete) Source.Dispose();
        }
    }

    internal void Complete()
    {
        complete = true;
        if (!cancelling) Source.Dispose();
    }
}
