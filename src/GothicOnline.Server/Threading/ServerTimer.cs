namespace GothicOnline;

/// <summary>Timer handle. Cancel and Dispose can be called repeatedly, including from the callback.</summary>
public sealed class ServerTimer : IDisposable
{
    private readonly ServerTimers owner;
    internal Action Callback { get; }
    public TimeSpan? Interval { get; }
    private volatile bool active = true;
    public bool IsActive => active;
    internal ServerTimer(ServerTimers owner, TimeSpan? interval, Action callback) { this.owner = owner; Interval = interval; Callback = callback; }
    internal void Complete() => active = false;
    public void Cancel() => active = false;
    public void Dispose() => Cancel();
}
