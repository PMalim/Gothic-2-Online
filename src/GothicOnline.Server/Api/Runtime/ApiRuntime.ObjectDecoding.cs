using GothicOnline.Scripting;

namespace GothicOnline.Api;

internal sealed partial class ApiRuntime
{
    /// <summary>Clones a borrowed Squirrel reference so the wrapper owns its lifetime.</summary>
    private NativeObject DecodeObject(Type type, object raw, EventScope? scope)
    {
        if (raw is not GameObject game) throw Contract(raw, type);
        var clone = Clone(game);
        NativeObject wrapper;
        try { wrapper = Wrap(type, clone); }
        catch { clone.Dispose(); throw; }
        scope?.Track(wrapper);
        return wrapper;
    }

    /// <summary>Takes ownership of handle; on failure the caller disposes it.</summary>
    private NativeObject Wrap(Type type, GameObject handle)
    {
        NativeObject wrapper = type == typeof(NpcActionDefinition)
            ? new NpcActionDefinition(server, handle)
            : ApiObjectFactory.Wrap(ScriptKind(type), server, handle);
        if (!type.IsInstanceOfType(wrapper)) throw Contract(handle, type);
        return wrapper;
    }

    private static string ScriptKind(Type type) =>
        type == typeof(ScriptQueue) ? "queue"
        : type == typeof(ScriptTable) ? "table"
        : type == typeof(ScriptFunction) ? "function"
        : type == typeof(ScriptClass) ? "class"
        : type == typeof(Blob) ? "blob"
        : type.Name;

    private GameObject Clone(GameObject raw) => (GameObject)server.Invoke(Operation.Identity, 0, null, [raw])!;

    /// <summary>Wraps a dynamic object according to its Squirrel class.</summary>
    private ScriptValue Dynamic(object? raw, EventScope? scope)
    {
        if (raw is object?[] array) return new(array.Select(value => Dynamic(value, scope)).ToArray());
        if (raw is GameObject game)
        {
            string name = (string)server.Invoke(Operation.TypeInfo, game.GetHandle(server), null, [])!;
            var wrapper = ApiObjectFactory.Wrap(name, server, Clone(game));
            scope?.Track(wrapper);
            return new(wrapper);
        }
        return new(raw);
    }
}
