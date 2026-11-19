namespace GothicOnline.Scripting;

/// <summary>A retained Squirrel instance, table, class, or callable. Dispose on completion.</summary>
public sealed class GameObject : IDisposable
{
    private readonly Server server;
    private long handle;
    internal GameObject(Server server, long handle) { this.server = server; this.handle = handle; }
    internal long GetHandle(Server expectedServer)
    {
        if (!ReferenceEquals(server, expectedServer)) throw new ArgumentException("Object belongs to a different server session.");
        long current = Interlocked.Read(ref handle);
        ObjectDisposedException.ThrowIf(current == 0, this);
        return current;
    }
    public T Get<T>(object key) => BridgeValues.Convert<T>(server.Invoke(Operation.Get, GetHandle(server), null, [key]));
    public void Set(object key, object? value) => server.Invoke(Operation.Set, GetHandle(server), null, [key, value]);
    public object? Call(string method, params object?[] arguments) => server.Invoke(Operation.Call, GetHandle(server), Validate.Text(method), arguments);
    public T Call<T>(string method, params object?[] arguments) => BridgeValues.Convert<T>(Call(method, arguments));
    public void Dispose() { Release(); GC.SuppressFinalize(this); }
    private void Release()
    {
        long current = Interlocked.Exchange(ref handle, 0);
        if (current != 0) server.Bridge.Release(current);
    }
    ~GameObject() => Release();
}
