namespace GothicOnline;

/// <summary>
/// Timery zarządzane przez SDK, napędzane zegarem ticków serwera (bez wywołań natywnych na tick).
/// Callbacki wykonują się na wątku gry; dokładność jest równa okresowi ticka G2O.
/// </summary>
public sealed class ServerTimers
{
    private readonly Server server;
    private readonly PriorityQueue<ServerTimer, (TimeSpan Due, long Order)> queue = new();
    private long order;
    internal ServerTimers(Server server) => this.server = server;

    /// <summary>Wywołuje callback raz, po upływie delay (0 = w najbliższym ticku).</summary>
    public ServerTimer After(TimeSpan delay, Action callback)
    {
        if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay), "Expected a non-negative delay.");
        return Schedule(delay, null, callback);
    }

    /// <summary>Wywołuje callback co interval, pierwszy raz po upływie interval. Zatrzymaj przez Dispose/Cancel.</summary>
    public ServerTimer Every(TimeSpan interval, Action callback)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval), "Expected a positive interval.");
        return Schedule(interval, interval, callback);
    }

    /// <summary>Liczba aktywnych timerów.</summary>
    public int Count { get { server.CheckThread(); return queue.UnorderedItems.Count(item => item.Element.IsActive); } }

    private ServerTimer Schedule(TimeSpan delay, TimeSpan? interval, Action callback)
    {
        server.CheckThread();
        Validate.Synchronous(callback);
        var timer = new ServerTimer(this, interval, callback);
        Enqueue(timer, server.Clock.Elapsed + delay);
        return timer;
    }

    private void Enqueue(ServerTimer timer, TimeSpan due) => queue.Enqueue(timer, (due, order++));

    internal void Advance(TimeSpan now)
    {
        // Timers added by callbacks during this pass and due now also run in this tick.
        while (queue.TryPeek(out var timer, out var key) && key.Due <= now)
        {
            queue.Dequeue();
            if (!timer.IsActive) continue;
            if (timer.Interval is not { } interval) timer.Complete();
            try { timer.Callback(); }
            catch (Exception error) { server.Log($"Timer failed: {error}"); }
            if (timer.IsActive && timer.Interval is { } repeat)
            {
                // A late server does not replay every missed interval: catch up at most to "now".
                TimeSpan next = key.Due + repeat;
                Enqueue(timer, next > now ? next : now + repeat);
            }
        }
    }

    internal void CancelAll()
    {
        while (queue.TryDequeue(out var timer, out _)) timer.Complete();
    }
}
