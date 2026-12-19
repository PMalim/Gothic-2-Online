using GothicOnline.Scripting;

namespace GothicOnline.Api;

/// <summary>
/// Encodes arguments, invokes native bindings and decodes results to C# types.
/// The runtime is divided by responsibility:
/// <list type="bullet">
/// <item><c>ApiRuntime.cs</c> handles calls and shutdown cleanup.</item>
/// <item><c>ApiRuntime.Encoding.cs</c> encodes managed values for the bridge.</item>
/// <item><c>ApiRuntime.Decoding.cs</c> decodes records, enums and objects.</item>
/// <item><c>ApiRuntime.Objects.cs</c> handles tables, blobs, Squirrel calls and NPC actions.</item>
/// <item><c>ApiRuntime.Callbacks.cs</c> handles callbacks, events and timers.</item>
/// </list>
/// </summary>
internal sealed partial class ApiRuntime(Server server) : IDisposable
{
    internal static object?[] Concat(object?[] head, ScriptValue[] tail) => [.. head, .. tail.Cast<object?>()];

    internal GameObject Construct(int binding, object?[] args) => (GameObject)InvokeRaw(binding, null, args)!;

    internal T Invoke<T>(int binding, NativeObject? target, object?[] args)
    {
        object? raw = InvokeRaw(binding, target, args);
        // A fresh native object result is owned by nobody else: wrap its handle directly
        // instead of cloning it (saves one bridge round trip per object result).
        if (TypeTraits<T>.IsWrappableObject && raw is GameObject owned)
        {
            NativeObject wrapper;
            try { wrapper = Wrap(typeof(T), owned); }
            catch { owned.Dispose(); throw; }
            return (T)(object)wrapper;
        }
        try { return Decode<T>(raw); }
        finally { Release(raw); }
    }

    internal void InvokeVoid(int binding, NativeObject? target, object?[] args) => Release(InvokeRaw(binding, target, args));

    /// <summary>Invokes a chainable method and returns the original wrapper.</summary>
    internal T InvokeSelf<T>(int binding, T target, object?[] args) where T : NativeObject
    {
        InvokeVoid(binding, target, args);
        return target;
    }

    /// <summary>
    /// Runs every binding (root getters taking one entity id) for every id inside the native module.
    /// Returns the raw row-major results; the caller decodes them with Decode and releases them with Release.
    /// </summary>
    internal object?[] Batch(int[] bindingIds, int[] entityIds)
    {
        server.CheckThread();
        if (entityIds.Length == 0) return [];
        object? raw = server.Invoke(Operation.Batch, 0, null, [bindingIds, entityIds]);
        if (raw is object?[] rows && rows.Length == bindingIds.Length * entityIds.Length) return rows;
        Release(raw);
        throw new GothicApiContractException("Native batch returned an unexpected result.");
    }

    private object? InvokeRaw(int binding, NativeObject? target, object?[] args)
    {
        server.CheckThread();
        target?.Ensure(server);
        using var temporary = new TemporaryObjects();
        var encoded = new object?[args.Length + 1];
        encoded[0] = binding;
        for (int i = 0; i < args.Length; i++) encoded[i + 1] = Encode(args[i], temporary);
        return server.Invoke(Operation.Binding, target?.Handle.GetHandle(server) ?? 0, null, encoded);
    }

    /// <summary>
    /// Removes native timers, event handlers, NPC actions and lifecycle callbacks during shutdown.
    /// This releases references to code in the unloading game mode.
    /// </summary>
    public void Dispose()
    {
        foreach (var (id, registration) in timers)
        {
            try { Release(server.Call("killTimer", id.Value)); }
            catch (Exception error) { server.Log(error.Message); }
            registration.Dispose();
        }
        foreach (var (eventName, function) in eventFunctions)
        {
            try { Release(server.Call("removeEventHandler", eventName, function.Handle)); }
            catch (Exception error) { server.Log(error.Message); }
            function.Dispose();
        }
        foreach (var npc in actionNpcs)
        {
            try { Release(server.Call("clearNpcActions", npc.Value)); }
            catch (Exception error) { server.Log(error.Message); }
        }
        if (lifecycleCallbacks.Count > 0)
        {
            using var empty = (GameObject)server.Invoke(Operation.Compile, 0, null, ["return function() {};"])!;
            foreach (var name in lifecycleCallbacks) Release(server.Call(name, empty));
        }
        foreach (var definition in actionTypes.Values) definition.Dispose();
        actionTypes.Clear();
        timers.Clear();
        eventFunctions.Clear();
        actionNpcs.Clear();
        lifecycleCallbacks.Clear();
    }
}
