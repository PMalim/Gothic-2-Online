using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Subskrypcje zdarzeń G2O. Subskrypcje o tym samym zdarzeniu, priorytecie, kształcie argumentów i filtrze dzielą jeden
/// handler natywny: argumenty przechodzą przez most raz i są tu rozsyłane w kolejności subskrypcji. Priorytet jest częścią
/// klucza, więc kolejność względem handlerów Squirrel się nie zmienia; różne filtry wymagają osobnych handlerów, bo filtr
/// działa w C++ przed wspólnym rozesłaniem.
/// </summary>
internal sealed unsafe class EventRouter(Server server, NativeBridge bridge)
{
    private readonly record struct GroupKey(string Event, int Priority, int Shape, string Filter);
    private sealed class Group(GroupKey key, long token)
    {
        internal GroupKey Key { get; } = key;
        internal long Token { get; } = token;
        internal List<(long Id, Action<GameEvent> Callback)> Subscribers { get; } = [];
    }

    private readonly Dictionary<GroupKey, Group> groups = [];
    private readonly Dictionary<long, Group> groupsByToken = [];
    private readonly Dictionary<long, Group> subscriptions = [];
    private static long nextId;

    /// <summary>Zdarzenie, którego handler właśnie działa (do sprawdzania ważności <see cref="GameEvent"/>).</summary>
    internal GameEvent? Current { get; private set; }
    internal (int Groups, int Subscriptions) Counts => (groupsByToken.Count, subscriptions.Count);

    internal IDisposable Subscribe(string eventName, Action<GameEvent> handler, int priority = 9999, int shape = -1, EventFilter? filter = null)
    {
        server.CheckThread();
        Validate.Synchronous(handler);
        Validate.Text(eventName);
        long[]? filterIds = filter?.Ids(server);
        int throttle = filter?.ThrottleMs ?? 0;
        var key = new GroupKey(eventName, priority, shape, filterIds is null ? "" : string.Join(",", filterIds) + "|" + throttle);
        if (!groups.TryGetValue(key, out var group))
        {
            long token = Interlocked.Increment(ref nextId);
            bridge.Subscribe(eventName, token, priority, shape, filterIds, throttle);
            group = new Group(key, token);
            groups.Add(key, group);
            groupsByToken.Add(token, group);
        }
        long id = Interlocked.Increment(ref nextId);
        group.Subscribers.Add((id, handler));
        subscriptions.Add(id, group);
        return new Subscription(this, id);
    }

    /// <summary>Wywołanie z modułu natywnego: zdarzenie G2O dla grupy o danym tokenie.</summary>
    internal void Dispatch(long token, NativeValue* values, int count)
    {
        server.CheckThread();
        bridge.DrainReleases();
        if (!groupsByToken.TryGetValue(token, out var group)) return;
        // Snapshot: subscribers added during this emission start with the next one; removed ones are skipped.
        foreach (var (id, callback) in group.Subscribers.ToArray())
        {
            if (!subscriptions.ContainsKey(id)) continue;
            // Each subscriber gets its own decoded arguments (own GameObject references, which belong to the
            // recipient and may be retained after the callback). Handlers stay isolated from each other's failures.
            object?[] arguments = new object?[count];
            GameEvent? gameEvent = null;
            GameEvent? previous = Current;
            try
            {
                for (int i = 0; i < count; i++) arguments[i] = bridge.Read(values[i]);
                gameEvent = new GameEvent(server, group.Key.Event, arguments);
                Current = gameEvent;
                callback(gameEvent);
            }
            catch (Exception error) { server.Log($"Event handler failed: {error}"); }
            finally { gameEvent?.Complete(); Current = previous; }
        }
    }

    private void Remove(long id)
    {
        if (server.IsDisposed) return;
        server.CheckThread();
        if (!subscriptions.TryGetValue(id, out var group)) return;
        if (group.Subscribers.Count == 1)
        {
            // Last subscriber: remove the shared native handler first, so a failure keeps state consistent.
            if (!bridge.Unsubscribe(group.Token)) throw new InvalidOperationException("Cannot remove G2O event handler.");
            groups.Remove(group.Key);
            groupsByToken.Remove(group.Token);
        }
        group.Subscribers.RemoveAll(entry => entry.Id == id);
        subscriptions.Remove(id);
    }

    /// <summary>Koniec sesji: usuwa wszystkie handlery natywne.</summary>
    internal void Clear()
    {
        foreach (long token in groupsByToken.Keys.ToArray())
            if (!bridge.Unsubscribe(token)) server.Log($"Could not remove event subscription {token}; native shutdown will retry.");
        groups.Clear();
        groupsByToken.Clear();
        subscriptions.Clear();
    }

    private sealed class Subscription(EventRouter router, long id) : IDisposable
    {
        private bool removed;
        public void Dispose()
        {
            if (removed) return;
            router.Remove(id);
            removed = true;
        }
    }
}
