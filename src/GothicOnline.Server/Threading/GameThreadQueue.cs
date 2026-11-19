using System.Collections.Concurrent;

namespace GothicOnline;

/// <summary>Praca zlecona na wątek gry (<see cref="Server.Post"/>, kontekst synchronizacji); wykonywana na początku ticka.</summary>
internal sealed class GameThreadQueue(Server server)
{
    private const int MaxPerTick = 1000;
    private readonly ConcurrentQueue<Action<Server>> posted = new();
    private readonly object gate = new();
    private bool closed;

    internal int Count => posted.Count;

    /// <summary>Z dowolnego wątku; po zatrzymaniu trybu zgłasza ObjectDisposedException.</summary>
    internal void Post(Action<Server> action)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, server);
            posted.Enqueue(action);
        }
    }

    /// <summary>Z kontekstu synchronizacji (kontynuacje await); po zatrzymaniu trybu ciche odrzucenie.</summary>
    internal void TryPost(SendOrPostCallback callback, object? state)
    {
        lock (gate)
        {
            if (closed) return;
            posted.Enqueue(_ => callback(state));
        }
    }

    internal void Drain()
    {
        // Bound the snapshot, so self-posting jobs cannot monopolize a tick.
        int count = Math.Min(posted.Count, MaxPerTick);
        for (int i = 0; i < count && posted.TryDequeue(out var action); i++)
        {
            try { action(server); } catch (Exception error) { server.Log($"Posted action failed: {error}"); }
        }
    }

    internal void Close()
    {
        lock (gate)
        {
            closed = true;
            posted.Clear();
        }
    }
}
