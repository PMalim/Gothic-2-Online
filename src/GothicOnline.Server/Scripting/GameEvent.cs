namespace GothicOnline.Scripting;

public sealed class GameEvent
{
    private readonly Server server;
    private bool active = true;
    public string Name { get; }
    public IReadOnlyList<object?> Arguments { get; }
    internal GameEvent(Server server, string name, object?[] arguments) { this.server = server; Name = name; Arguments = arguments; }
    public T Get<T>(int index) => BridgeValues.Convert<T>(Arguments[index]);
    /// <summary>Cancels the current G2O event synchronously, if the event supports it.</summary>
    public void Cancel()
    {
        EnsureCurrent();
        server.Call("cancelEvent");
    }
    internal void EnsureCurrent()
    {
        server.CheckThread();
        if (!active || !ReferenceEquals(server.EventRouter.Current, this))
            throw new InvalidOperationException("This operation is only valid in the originating event callback, outside nested events.");
    }
    internal void RequireCount(int count)
    {
        if (Arguments.Count != count)
            throw new GothicApiContractException($"Event {Name} expected {count} arguments; G2O supplied {Arguments.Count}.");
    }
    internal void Complete() => active = false;
}
