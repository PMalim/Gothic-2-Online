namespace GothicOnline;

/// <summary>
/// Game-thread synchronization context that schedules captured continuations on a server tick.
/// Pending continuations are discarded when the session stops.
/// </summary>
internal sealed class ServerSynchronizationContext(Server server) : SynchronizationContext
{
    public override void Post(SendOrPostCallback callback, object? state) => server.Queue.TryPost(callback, state);
    public override void Send(SendOrPostCallback callback, object? state)
    {
        server.CheckThread();
        callback(state);
    }
    public override SynchronizationContext CreateCopy() => this;
}
