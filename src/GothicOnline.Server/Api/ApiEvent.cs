using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

public abstract class ApiEvent
{
    internal EventScope Scope { get; }
    internal ApiEvent(EventScope scope) => Scope = scope;
}

public abstract class CancellableApiEvent : ApiEvent
{
    internal CancellableApiEvent(EventScope scope) : base(scope) { }
    public void Cancel() => Scope.Cancel();
}

internal sealed class EventScope(Server server, GameEvent? gameEvent = null) : IDisposable
{
    private bool active = true;
    private readonly List<IDisposable> resources = [];
    internal void Ensure()
    {
        server.CheckThread();
        if (!active) throw new InvalidOperationException("This native value belongs to a completed callback.");
        gameEvent?.EnsureCurrent();
    }
    internal void Track(IDisposable value)
    {
        resources.Add(value);
        if (value is NativeObject instance) instance.ScopeGuard = Ensure;
    }
    internal void Cancel() { Ensure(); (gameEvent ?? throw new InvalidOperationException("Not an event callback.")).Cancel(); }
    public void Dispose() { active = false; foreach (var resource in resources) resource.Dispose(); resources.Clear(); }
}
