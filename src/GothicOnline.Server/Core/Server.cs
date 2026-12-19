using System.ComponentModel;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Game-mode entry point for entities, events, timers, commands and scripting.
/// Use SDK services on the game thread. From a background thread, use <see cref="Post"/>.
/// </summary>
public sealed partial class Server
{
    private readonly int ownerThread = Environment.CurrentManagedThreadId;
    private readonly AsyncScheduler scheduler;
    private volatile bool disposed;
    private int? maxSlots;

    internal NativeBridge Bridge { get; }
    internal EventRouter EventRouter { get; }
    internal FunctionRegistry Functions { get; }
    internal GameThreadQueue Queue { get; }
    internal NativeConstants Constants { get; }

    internal bool IsDisposed => disposed;
    internal bool IsGameThread => Environment.CurrentManagedThreadId == ownerThread;
    /// <summary>OS thread id of the game thread (as shown in the Visual Studio Threads window).</summary>
    internal int GameThreadOsId { get; } = NativeThread.CurrentId();
    internal bool? PreviousVersionUnloaded { get; set; }
    internal volatile bool ReloadRequested;

    public PlayerCollection Players { get; }
    public NpcCollection Npcs { get; }
    public ServerEvents Events { get; }
    public ServerClock Clock { get; }
    /// <summary>One-shot and repeating timers on the game thread, cancelled when the game mode stops.</summary>
    public ServerTimers Timers { get; }
    public Chat Chat { get; }
    /// <summary>Complete documented server/shared API, with concrete classes, methods and event payloads.</summary>
    public Api.GothicApi Api { get; }
    /// <summary>Dynamic access to Squirrel functions and custom modules, with runtime type checks.</summary>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public ScriptingApi Scripting { get; }

    private ServerDiagnostics? diagnostics;
    private ScriptExportService? exports;
    private Network.NetworkService? network;
    private Cef.CefService? cef;
    private Commands.CommandService? commands;
    /// <summary>Process snapshots and memory dumps for troubleshooting.</summary>
    public ServerDiagnostics Diagnostics => diagnostics ??= new ServerDiagnostics(this);
    /// <summary>Register [ScriptExport] methods callable from Squirrel through csharpCall.</summary>
    public ScriptExportService Exports => exports ??= new ScriptExportService(this);
    /// <summary>Typed messages shared by a C# game mode and its generated Squirrel client script.</summary>
    public Network.NetworkService Network => network ??= new Network.NetworkService(this);
    /// <summary>Opt-in event bridge to the client's in-game CEF page.</summary>
    public Cef.CefService Cef { get { CheckThread(); return cef ??= new Cef.CefService(this); } }
    /// <summary>Attribute-based chat commands with a built-in help command.</summary>
    public Commands.CommandService Commands => commands ??= new Commands.CommandService(this);

    /// <summary>True when the game mode starts after a reload on a running server.</summary>
    public bool IsHotReload { get; internal set; }
    public int MaxSlots { get { CheckThread(); return maxSlots ??= Call<int>("getMaxSlots"); } }

    internal Server(NativeApi api, string gamemodeDirectory)
    {
        GamemodeDirectory = gamemodeDirectory;
        Bridge = new NativeBridge(this, api);
        Compatibility = new(api.Version);
        RequireCoreFunctions();
        EventRouter = new EventRouter(this, Bridge);
        Functions = new FunctionRegistry(this, Bridge);
        Queue = new GameThreadQueue(this);
        Constants = new NativeConstants(this);
        Players = new PlayerCollection(this);
        Npcs = new NpcCollection(this);
        Scripting = new ScriptingApi(this);
        Chat = new Chat(this);
        Api = new Api.GothicApi(this);
        Clock = new ServerClock(this);
        Timers = new ServerTimers(this);
        Events = new ServerEvents(this);
        scheduler = new AsyncScheduler(this);
        TrackLifecycle();
    }

    /// <summary>
    /// SDK handlers bracket game-mode handlers to advance the tick and track players and NPCs.
    /// Join handlers see the new player. Disconnect handlers can still read the departing player.
    /// </summary>
    private void TrackLifecycle()
    {
        EventRouter.Subscribe("onTick", e =>
        {
            e.RequireCount(0);
            Clock.Advance();
            scheduler.CompleteNextTick();
            Timers.Advance(Clock.Elapsed);
            Queue.Drain();
        }, int.MinValue);
        EventRouter.Subscribe("onPlayerJoin", e => { e.RequireCount(1); Players.Attach(e.Get<int>(0), newConnection: true); }, int.MinValue);
        EventRouter.Subscribe("onPlayerDisconnect", e => { e.RequireCount(2); Players.BeginDisconnect(e.Get<int>(0)); }, int.MinValue);
        EventRouter.Subscribe("onPlayerDisconnect", e => { e.RequireCount(2); Players.EndDisconnect(e.Get<int>(0)); }, int.MaxValue);
        EventRouter.Subscribe("onNpcCreated", e => { e.RequireCount(1); Npcs.Attach(e.Get<int>(0), newEntity: true); }, int.MinValue);
        EventRouter.Subscribe("onNpcDestroyed", e => { e.RequireCount(1); Npcs.BeginDestroy(e.Get<int>(0)); }, int.MinValue);
        EventRouter.Subscribe("onNpcDestroyed", e => { e.RequireCount(1); Npcs.EndDestroy(e.Get<int>(0)); }, int.MaxValue);
    }

    public void Log(string message)
    {
        CheckThread();
        Bridge.Log("[C#] " + message);
    }

    /// <summary>
    /// Requests a game-mode reload from disk at the end of the current tick.
    /// With <c>hotReload</c> enabled in <c>csharpStart</c>, the published DLL remains writable.
    /// </summary>
    public void RequestReload() { CheckThread(); ReloadRequested = true; }

    // --- Game thread and async work ---

    /// <summary>Schedules work for the next server tick; safe to call from a background thread.</summary>
    public void Post(Action<Server> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Validate.Synchronous(action);
        Queue.Post(action);
    }
    /// <summary>Completes on the game thread at the start of the next server tick.</summary>
    public Task NextTick() { CheckThread(); return scheduler.NextTick(); }
    /// <summary>Waits using the server clock. The continuation runs on the game thread and stopping the game mode cancels the wait.</summary>
    public Task Delay(TimeSpan delay, CancellationToken cancellationToken = default) { CheckThread(); return scheduler.Delay(delay, cancellationToken); }
    /// <summary>
    /// Starts asynchronous work from the game thread and logs its exceptions.
    /// Continuations that capture the server context return to the game thread and can use the G2O API.
    /// </summary>
    public void Run(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CheckThread();
        scheduler.Run(work);
    }

    internal void CheckThread()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!IsGameThread) throw new InvalidOperationException("G2O API must run on the server thread. Use Server.Post.");
    }

    // --- Dynamic Squirrel calls used by the typed and scripting APIs ---

    internal object? Invoke(Operation operation, long target, string? name, object?[] arguments) => Bridge.Invoke(operation, target, name, arguments);
    internal object? Call(string function, params object?[] arguments) => Invoke(Operation.Call, 0, Validate.Text(function), arguments);
    internal T Call<T>(string function, params object?[] arguments)
    {
        object? value = Call(function, arguments);
        try { return BridgeValues.Convert<T>(value); }
        catch { BridgeValues.Release(value); throw; }
    }
    internal T Constant<T>(string name) => BridgeValues.Convert<T>(Invoke(Operation.Constant, 0, Validate.Text(name), []));
    internal GameObject Create(string className, params object?[] arguments) => Call<GameObject>(className, arguments);
    internal Character CharacterFromId(int id) => id < MaxSlots ? Players.Attach(id) : Npcs.Attach(id);
    internal IReadOnlyList<Character> CharactersFromIds(IEnumerable<Api.EntityId> ids) => ids.Select(id => CharacterFromId(id.Value)).ToArray();

    /// <summary>Stops SDK work, removes G2O handlers and releases Squirrel references.</summary>
    internal void Dispose()
    {
        if (disposed) return;
        CheckThread();
        scheduler.LeaveContext();
        cef?.CancelRequests();
        Timers.CancelAll();
        scheduler.CancelPending();
        EventRouter.Clear();
        Api.DisposeOwnedResources();
        Functions.Clear();
        Players.InvalidateAll();
        Npcs.InvalidateAll();
        Queue.Close();
        disposed = true;
        Bridge.Close();
    }
}
