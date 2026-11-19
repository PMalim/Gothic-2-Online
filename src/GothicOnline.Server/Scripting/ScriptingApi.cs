using System.ComponentModel;

namespace GothicOnline.Scripting;

/// <summary>Jawnie dynamiczny dostęp do niestandardowych modułów i skryptów. Nie zastępuje typowanego API gry.</summary>
[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed class ScriptingApi
{
    private readonly Server server;
    internal ScriptingApi(Server server) => this.server = server;
    public object? Call(string function, params object?[] arguments) => server.Call(function, arguments);
    public T Call<T>(string function, params object?[] arguments) => server.Call<T>(function, arguments);
    public T Constant<T>(string name) => server.Constant<T>(name);
    public GameObject Create(string className, params object?[] arguments) => server.Create(className, arguments);
    public IDisposable Subscribe(string eventName, Action<GameEvent> handler, int priority = 9999)
    {
        Validate.UserPriority(priority);
        return server.EventRouter.Subscribe(eventName, handler, priority);
    }
}
