using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

public abstract class NativeObject : IDisposable
{
    internal Server Owner { get; }
    internal ApiRuntime Module => Owner.Api.Runtime;
    private GameObject? handle;
    private bool disposed;
    internal Action? ScopeGuard { get; set; }
    public bool IsDisposed => disposed || Owner.IsDisposed;
    internal GameObject Handle
    {
        get { Ensure(Owner); return handle ?? throw new InvalidOperationException("Native instance is not initialized."); }
    }
    internal NativeObject(Server owner, GameObject handle) { Owner = owner; this.handle = handle; }
    internal NativeObject(Server owner, int binding, object?[] arguments)
    { Owner = owner; handle = owner.Api.Runtime.Construct(binding, arguments); }
    internal void Ensure(Server expected)
    {
        Owner.CheckThread();
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!ReferenceEquals(expected, Owner)) throw new ArgumentException("Native objects belong to different server sessions.");
        ScopeGuard?.Invoke();
    }
    public virtual void Dispose()
    {
        if (disposed) return;
        disposed = true; handle?.Dispose(); handle = null;
    }
}

/// <summary>Table with keys/values explicitly represented as ScriptValue, for documented dynamic data.</summary>
public sealed class ScriptTable : NativeObject, IReadOnlyCollection<KeyValuePair<ScriptValue, ScriptValue>>
{
    internal ScriptTable(Server owner, GameObject value) : base(owner, value) { }
    public int Count => Module.TableEntries(this).Length;
    public ScriptValue this[ScriptValue key] => Module.TableValue(this, key);
    public IEnumerator<KeyValuePair<ScriptValue, ScriptValue>> GetEnumerator() => ((IEnumerable<KeyValuePair<ScriptValue, ScriptValue>>)Module.TableEntries(this)).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed class ScriptInstance : NativeObject
{
    internal ScriptInstance(Server owner, GameObject value) : base(owner, value) { }
}

public class ScriptClass : NativeObject
{
    internal ScriptClass(Server owner, GameObject value) : base(owner, value) { }
}

public sealed class NpcActionDefinition : ScriptClass
{
    internal NpcActionDefinition(Server owner, GameObject value) : base(owner, value) { }
}

public sealed class Blob : NativeObject
{
    internal Blob(Server owner, GameObject value) : base(owner, value) { }
    public byte[] ToArray() => (byte[])Owner.Invoke(Operation.BlobBytes, Handle.GetHandle(Owner), null, [])!;
    public int Length => ToArray().Length;
}

public sealed class ScriptFunction : NativeObject
{
    internal ScriptFunction(Server owner, GameObject value) : base(owner, value) { }
    public ScriptValue Invoke(params ScriptValue[] arguments) => Module.CallFunction(this, arguments);
}

/// <summary>Server half of a custom NPC action; provide the corresponding client action in G2O scripts.</summary>
public class NpcAction
{
    internal Server Owner { get; }
    public NpcAction(Server server) => Owner = server;
    public NpcActionDefinition Definition => Owner.Api.Runtime.ActionDefinition(GetType());
    public virtual void OnFinished(NpcId npcId, bool result) { }
    public virtual void OnSerialize(Packet packet) { }
}
