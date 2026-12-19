using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>An event with no payload. Dispose the returned subscription to remove the handler.</summary>
public sealed class ServerEvent
{
    private readonly Server server;
    private readonly string name;
    internal ServerEvent(Server server, string name) { this.server = server; this.name = name; }
    /// <param name="callback">Synchronous handler on the game thread.</param>
    /// <param name="priority">Lower values run earlier. The default is 9999.</param>
    /// <param name="filter">Optional throttle for an event with no character argument.</param>
    public IDisposable Subscribe(Action callback, int priority = 9999, EventFilter? filter = null)
    {
        Validate.Synchronous(callback);
        Validate.UserPriority(priority);
        if (filter?.Characters is not null) throw new ArgumentException($"{name} has no character argument; use EventFilter.Throttle only.", nameof(filter));
        return server.EventRouter.Subscribe(name, e => { e.RequireCount(0); callback(); }, priority, -1, filter);
    }
}

/// <summary>A typed event. The native argument count and types are checked before dispatch.</summary>
public sealed class ServerEvent<T>
{
    private readonly Func<Action<T>, int, EventFilter?, IDisposable> subscribe;
    private readonly bool hasCharacter;
    internal ServerEvent(Server server, string name, Func<GameEvent, T> decode, int shape = -1, bool hasCharacter = true)
    {
        this.hasCharacter = hasCharacter;
        subscribe = (callback, priority, filter) => server.EventRouter.Subscribe(name, e =>
        {
            try { callback(decode(e)); }
            finally { ReleaseArguments(e.Arguments); }
        }, priority, shape, filter);
    }
    /// <summary>Builds the typed event on top of a generated, schema-checked G2O event (scoped native values, Cancel).</summary>
    internal ServerEvent(Func<Action<T>, int, EventFilter?, IDisposable> subscribe, bool hasCharacter = true)
    {
        this.subscribe = subscribe;
        this.hasCharacter = hasCharacter;
    }
    /// <param name="callback">Synchronous handler on the game thread.</param>
    /// <param name="priority">Lower values run earlier. The default is 9999.</param>
    /// <param name="filter">Optional native character filter, throttle or both.</param>
    public IDisposable Subscribe(Action<T> callback, int priority = 9999, EventFilter? filter = null)
    {
        Validate.Synchronous(callback);
        Validate.UserPriority(priority);
        if (filter?.Characters is not null && !hasCharacter)
            throw new ArgumentException($"{typeof(T).Name} has no character argument; use EventFilter.Throttle only.", nameof(filter));
        return subscribe(callback, priority, filter);
    }
    private static void ReleaseArguments(IEnumerable<object?> arguments)
    {
        foreach (object? value in arguments)
        {
            if (value is GameObject native) native.Dispose();
            else if (value is object?[] array) ReleaseArguments(array);
        }
    }
}
