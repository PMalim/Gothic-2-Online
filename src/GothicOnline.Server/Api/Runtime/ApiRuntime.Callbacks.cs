using GothicOnline.Scripting;

namespace GothicOnline.Api;

// C# callbacks used by Squirrel functions, typed events, native timers and lifecycle hooks.
internal sealed partial class ApiRuntime
{
    private readonly Dictionary<TimerId, TimerRegistration> timers = [];
    private readonly List<(string Event, ScriptFunction Function)> eventFunctions = [];
    private readonly HashSet<string> lifecycleCallbacks = [];

    /// <summary>Arguments and results remain valid until the native module releases the result.</summary>
    private sealed record CallbackLifetime(IDisposable Scope, IDisposable Temporary) : IDisposable
    {
        public void Dispose()
        {
            Temporary.Dispose();
            Scope.Dispose();
        }
    }

    /// <summary>Exposes a C# callback with dynamically typed ScriptValue arguments to Squirrel.</summary>
    internal ScriptFunction CreateFunction(Delegate callback, Func<ScriptValue[], ScriptValue> invoke)
    {
        Validate.Synchronous(callback);
        return (ScriptFunction)CreateNativeValue(new CallbackValue(raw =>
        {
            var scope = new EventScope(server);
            try
            {
                var args = raw.Select(value => Dynamic(value, scope)).ToArray();
                return Output(invoke(args), scope);
            }
            catch { scope.Dispose(); throw; }
        }), "function");
    }

    /// <summary>Exposes a C# callback with typed arguments to Squirrel.</summary>
    internal ScriptFunction CreateTypedFunction(Delegate callback, Func<object?[], object?> invoke, params Type[] types)
    {
        Validate.Synchronous(callback);
        return (ScriptFunction)CreateNativeValue(new CallbackValue(raw =>
        {
            var scope = new EventScope(server);
            try
            {
                if (raw.Length != types.Length) throw new GothicApiContractException($"Callback expected {types.Length} arguments; got {raw.Length}.");
                var args = raw.Select((value, i) => Decode(types[i], value, scope)).ToArray();
                return Output(invoke(args), scope);
            }
            catch { scope.Dispose(); throw; }
        }), "function");
    }

    private CallbackOutput Output(object? result, EventScope scope)
    {
        var temporary = new TemporaryObjects();
        try { return new CallbackOutput(Encode(result, temporary), new CallbackLifetime(scope, temporary)); }
        catch { temporary.Dispose(); throw; }
    }

    /// <summary>Subscribes to a generated event. Its native arguments are valid only during the handler.</summary>
    internal IDisposable Subscribe<T>(string name, int count, Action<T> handler, Func<EventScope, IReadOnlyList<object?>, T> create,
        int priority, EventFilter? filter = null, bool hasCharacter = true)
    {
        Validate.Synchronous(handler);
        Validate.UserPriority(priority);
        if (filter?.Characters is not null && !hasCharacter)
            throw new ArgumentException($"{name} has no character argument; use EventFilter.Throttle only.", nameof(filter));
        return server.EventRouter.Subscribe(name, e =>
        {
            e.RequireCount(count);
            using var scope = new EventScope(server, e);
            try { handler(create(scope, e.Arguments)); }
            finally
            {
                foreach (var value in e.Arguments) Release(value);
            }
        }, priority, -1, filter);
    }

    // --- G2O timers retain callbacks until cancellation or the last invocation. ---

    private sealed class TimerRegistration(ScriptFunction function, int remaining) : IDisposable
    {
        internal ScriptFunction Function { get; } = function;
        internal int Remaining = remaining;
        internal TimerId? Id;
        public void Dispose() => Function.Dispose();
    }

    internal TimerId? SetTimer(int binding, ScriptFunction function, int interval, int times, ScriptValue[] args)
    {
        if (interval < 50) throw new ArgumentOutOfRangeException(nameof(interval), "G2O timers require at least 50 ms.");
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        function.Ensure(server);
        var registration = new TimerRegistration(new ScriptFunction(server, Clone(function.Handle)), times);
        // Typed callback adapter: timer arguments are borrowed only for this invocation.
        using var forwarding = CreateTimerFunction(registration);
        try
        {
            var result = Invoke<TimerId?>(binding, null, Concat([forwarding, interval, times], args));
            if (result.HasValue)
            {
                registration.Id = result;
                timers.Add(result.Value, registration);
            }
            else registration.Dispose();
            return result;
        }
        catch { registration.Dispose(); throw; }
    }

    private ScriptFunction CreateTimerFunction(TimerRegistration registration) => CreateFunction((Action<ScriptValue[]>)(_ => { }), values =>
    {
        try
        {
            using var result = CallFunction(registration.Function, values);
            return default;
        }
        finally
        {
            // Last execution of a timer with a fixed count: G2O drops it, so release our function too.
            if (registration.Remaining > 0 && --registration.Remaining == 0 && registration.Id is { } id)
            {
                timers.Remove(id);
                registration.Dispose();
            }
        }
    });

    internal void KillTimer(int binding, TimerId id)
    {
        InvokeVoid(binding, null, [id]);
        if (timers.Remove(id, out var registration)) registration.Dispose();
    }

    internal void SetTimerExecuteTimes(int binding, TimerId id, int times)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        InvokeVoid(binding, null, [id, times]);
        if (timers.TryGetValue(id, out var registration)) registration.Remaining = times;
    }

    internal void SetTimerInterval(int binding, TimerId id, int interval)
    {
        if (interval < 50) throw new ArgumentOutOfRangeException(nameof(interval));
        InvokeVoid(binding, null, [id, interval]);
    }

    // --- Squirrel event handlers and lifecycle callbacks ---

    internal bool AddEventHandler(int binding, string name, ScriptFunction function, int priority)
    {
        Validate.UserPriority(priority);
        bool result = Invoke<bool>(binding, null, [name, function, priority]);
        if (result) eventFunctions.Add((name, new ScriptFunction(server, Clone(function.Handle))));
        return result;
    }

    /// <summary>Native identity, rather than managed wrapper identity, determines matching.</summary>
    internal bool RemoveEventHandler(int binding, string name, ScriptFunction function) => Invoke<bool>(binding, null, [name, function]);

    internal void SetLifecycleCallback(int binding, string name, ScriptFunction function)
    {
        InvokeVoid(binding, null, [function]);
        lifecycleCallbacks.Add(name);
    }
}
