using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

// Squirrel tables, blobs, function calls and NPC actions used from C#.
internal sealed partial class ApiRuntime
{
    private readonly Dictionary<Type, NpcActionDefinition> actionTypes = [];
    private readonly HashSet<NpcId> actionNpcs = [];

    internal ScriptValue TableValue(ScriptTable table, ScriptValue key)
    {
        table.Ensure(server);
        using var temporary = new TemporaryObjects();
        object? raw = server.Invoke(Operation.Get, table.Handle.GetHandle(server), null, [Encode(key, temporary)]);
        try { return Dynamic(raw, null); }
        finally { Release(raw); }
    }

    internal KeyValuePair<ScriptValue, ScriptValue>[] TableEntries(ScriptTable table)
    {
        table.Ensure(server);
        var raw = (object?[])server.Invoke(Operation.Entries, table.Handle.GetHandle(server), null, [])!;
        try
        {
            var result = new KeyValuePair<ScriptValue, ScriptValue>[raw.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = new(Dynamic(raw[2 * i], null), Dynamic(raw[2 * i + 1], null));
            return result;
        }
        finally { Release(raw); }
    }

    internal Blob CreateBlob(byte[] bytes) => (Blob)CreateNativeValue(new BlobPayload(bytes), "blob");

    internal ScriptTable CreateTable(IEnumerable<KeyValuePair<ScriptValue, ScriptValue>> entries)
    {
        using var temporary = new TemporaryObjects();
        var table = new Hashtable();
        foreach (var entry in entries) table.Add(Encode(entry.Key, temporary)!, Encode(entry.Value, temporary));
        return (ScriptTable)CreateNativeValue(table, "table");
    }

    /// <summary>Creates a Squirrel object with its own reference from a managed table, blob or function.</summary>
    private NativeObject CreateNativeValue(object value, string kind)
    {
        var raw = (GameObject)server.Invoke(Operation.Identity, 0, null, [value])!;
        return ApiObjectFactory.Wrap(kind, server, raw);
    }

    internal ScriptValue CallFunction(ScriptFunction function, ScriptValue[] args)
    {
        function.Ensure(server);
        using var temporary = new TemporaryObjects();
        object?[] encoded = args.Select(arg => Encode(arg, temporary)).ToArray();
        object? raw = server.Invoke(Operation.CallValue, function.Handle.GetHandle(server), null, encoded);
        try { return Dynamic(raw, null); }
        finally { Release(raw); }
    }

    /// <summary>Creates or reuses the Squirrel NpcAction subclass for a managed action type.</summary>
    internal NpcActionDefinition ActionDefinition(Type type)
    {
        server.CheckThread();
        if (actionTypes.TryGetValue(type, out var definition)) return definition;
        const string code = "return class extends NpcAction { _finished = null; _serialize = null; " +
            "constructor(finished, serialize) { _finished = finished; _serialize = serialize; } " +
            "function onFinished(npc_id, result) { _finished(npc_id, result); } " +
            "function onSerialize(packet) { _serialize(packet); } }";
        var raw = (GameObject)server.Invoke(Operation.Compile, 0, null, [code])!;
        definition = new(server, raw);
        actionTypes.Add(type, definition);
        return definition;
    }

    /// <summary>Creates a Squirrel action whose finish and serialization hooks call the C# action.</summary>
    private GameObject MaterializeAction(NpcAction action)
    {
        using var finished = CreateTypedFunction((Action<NpcId, bool>)action.OnFinished,
            args => { action.OnFinished((NpcId)args[0]!, (bool)args[1]!); return null; }, typeof(NpcId), typeof(bool));
        using var serialize = CreateTypedFunction((Action<Packet>)action.OnSerialize,
            args => { action.OnSerialize((Packet)args[0]!); return null; }, typeof(Packet));
        var definition = ActionDefinition(action.GetType());
        return (GameObject)server.Invoke(Operation.CallValue, definition.Handle.GetHandle(server), null, [finished.Handle, serialize.Handle])!;
    }

    internal NpcActionId PushAction(int binding, NpcId npc, NpcAction action)
    {
        actionNpcs.Add(npc);
        return Invoke<NpcActionId>(binding, null, [npc, action]);
    }
}
