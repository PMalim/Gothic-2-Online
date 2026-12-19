using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

public sealed class GothicApi
{
    internal ApiRuntime Runtime { get; }
    public ServerApi Server { get; }
    public SharedApi Shared { get; }
    public ApiEvents Events { get; }
    public ApiConstants Constants { get; }
    public Daedalus Daedalus { get; }
    public ItemsGround ItemsGround { get; }
    public Sky Sky { get; }
    public Mds Mds { get; }
    public JsonApi Json { get; }
    internal GothicApi(Server server)
    {
        Runtime = new(server);
        Server = new(Runtime); Shared = new(Runtime); Events = new(Runtime); Constants = new(Runtime);
        Daedalus = new(Runtime); ItemsGround = new(Runtime); Sky = new(Runtime); Mds = new(Runtime); Json = new(Runtime);
    }
    public Blob CreateBlob(ReadOnlySpan<byte> bytes) => Runtime.CreateBlob(bytes.ToArray());
    public ScriptFunction CreateFunction(Action callback) => Runtime.CreateFunction(callback, values => { if (values.Length != 0) throw new GothicApiContractException("Callback requires zero arguments."); callback(); return default; });
    public ScriptFunction CreateFunction(Action<ScriptValue[]> callback) => Runtime.CreateFunction(callback, values => { callback(values); return default; });
    public ScriptFunction CreateFunction(Func<ScriptValue[], ScriptValue> callback) => Runtime.CreateFunction(callback, callback);
    public ScriptFunction CreateFunction<T>(Action<T> callback) => Runtime.CreateTypedFunction(callback, args => { callback((T)args[0]!); return null; }, typeof(T));
    public ScriptFunction CreateFunction<T1,T2>(Action<T1,T2> callback) => Runtime.CreateTypedFunction(callback, args => { callback((T1)args[0]!, (T2)args[1]!); return null; }, typeof(T1), typeof(T2));
    public ScriptFunction CreateFunction<T1,T2,T3>(Action<T1,T2,T3> callback) => Runtime.CreateTypedFunction(callback, args => { callback((T1)args[0]!, (T2)args[1]!, (T3)args[2]!); return null; }, typeof(T1), typeof(T2), typeof(T3));
    public ScriptTable CreateTable(IEnumerable<KeyValuePair<ScriptValue,ScriptValue>> entries) => Runtime.CreateTable(entries);
    internal void DisposeOwnedResources() => Runtime.Dispose();
}
