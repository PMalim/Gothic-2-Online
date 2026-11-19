namespace GothicOnline;

/// <summary>Uchwyt timera. Dispose/Cancel zatrzymuje go; jest bezpieczne wielokrotnie i z wnętrza callbacku.</summary>
public sealed class ServerTimer : IDisposable
{
    private readonly ServerTimers owner;
    internal Action Callback { get; }
    public TimeSpan? Interval { get; }
    public bool IsActive { get; private set; } = true;
    internal ServerTimer(ServerTimers owner, TimeSpan? interval, Action callback) { this.owner = owner; Interval = interval; Callback = callback; }
    internal void Complete() => IsActive = false;
    public void Cancel() => IsActive = false;
    public void Dispose() => Cancel();
}
