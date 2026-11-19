namespace GothicOnline;

/// <summary>
/// Kontekst synchronizacji wątku gry: kontynuacje <c>await</c> wracają na wątek serwera w kolejnym ticku.
/// Po zatrzymaniu sesji zaległe kontynuacje są odrzucane.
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
