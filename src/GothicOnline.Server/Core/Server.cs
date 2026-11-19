using System.ComponentModel;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Punkt wejścia trybu gry: usługi (gracze, NPC, zdarzenia, timery, komendy…), async na wątku gry i log.
/// Stan świata gry (czas, opis serwera, wyszukiwanie postaci) jest w <c>Server.Game.cs</c>.
/// Wszystkie metody poza <see cref="Post"/> działają tylko na wątku gry.
/// </summary>
public sealed partial class Server
{
    private readonly int ownerThread = Environment.CurrentManagedThreadId;
    private readonly AsyncScheduler scheduler;
    private volatile bool disposed;
    private int? maxSlots;

    // Wewnętrzne części sesji (Bridge/, Events/, Scripting/, Threading/).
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
    /// <summary>Timery SDK: After, Every. Callbacki na wątku gry, anulowane przy zatrzymaniu trybu.</summary>
    public ServerTimers Timers { get; }
    public Chat Chat { get; }
    /// <summary>Complete documented server/shared API, with concrete classes, methods and event payloads.</summary>
    public Api.GothicApi Api { get; }
    /// <summary>Niestandardowe moduły i skrypty; tutaj typy funkcji są sprawdzane dopiero w czasie wykonania.</summary>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public ScriptingApi Scripting { get; }

    private ServerDiagnostics? diagnostics;
    private ScriptExportService? exports;
    private Network.NetworkService? network;
    private Commands.CommandService? commands;
    /// <summary>Migawka stanu (wątki, pamięć, GC, subskrypcje) i zrzut pamięci .dmp do debugowania.</summary>
    public ServerDiagnostics Diagnostics => diagnostics ??= new ServerDiagnostics(this);
    /// <summary>Metody [ScriptExport] wywoływane ze skryptów .nut przez csharpCall("nazwa", ...).</summary>
    public ScriptExportService Exports => exports ??= new ScriptExportService(this);
    /// <summary>Typowane wiadomości [Message] między trybem C# a wygenerowanym skryptem klienta.</summary>
    public Network.NetworkService Network => network ??= new Network.NetworkService(this);
    /// <summary>Komendy czatu oparte na atrybutach [Command]; /help jest wbudowane.</summary>
    public Commands.CommandService Commands => commands ??= new Commands.CommandService(this);

    /// <summary>true, gdy tryb został przeładowany na działającym serwerze (hot-reload): onInit i onPlayerJoin już minęły.</summary>
    public bool IsHotReload { get; internal set; }
    public int MaxSlots { get { CheckThread(); return maxSlots ??= Call<int>("getMaxSlots"); } }

    internal Server(NativeApi api)
    {
        Bridge = new NativeBridge(this, api);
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
    /// Handlery SDK z priorytetem przed i po handlerach trybu: tick (zegar, timery, kolejka Post) oraz cykl życia
    /// graczy i NPC — tryb w swoim handlerze widzi już dołączonego gracza, a rozłączanego jeszcze może odczytać.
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
    /// Prosi o przeładowanie trybu z dysku na końcu bieżącego ticka (np. z komendy admina /reload).
    /// Nowa wersja jest wczytywana z dysku; przy hotReload = true w csharpStart plik DLL nie jest blokowany.
    /// </summary>
    public void RequestReload() { CheckThread(); ReloadRequested = true; }

    // ---- Wątek gry i async ----

    /// <summary>Schedules work for the next server tick; safe to call from a background thread.</summary>
    public void Post(Action<Server> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Validate.Synchronous(action);
        Queue.Post(action);
    }
    /// <summary>Zadanie kończące się w następnym ticku, na wątku gry: <c>await server.NextTick();</c></summary>
    public Task NextTick() { CheckThread(); return scheduler.NextTick(); }
    /// <summary>Opóźnienie liczone zegarem serwera; kontynuacja wraca na wątek gry. Anulowane przy zatrzymaniu trybu.</summary>
    public Task Delay(TimeSpan delay, CancellationToken cancellationToken = default) { CheckThread(); return scheduler.Delay(delay, cancellationToken); }
    /// <summary>
    /// Uruchamia asynchroniczną pracę z wątku gry (np. zapis do bazy) i loguje jej wyjątki.
    /// Kod po <c>await</c> wraca na wątek gry, więc może bezpiecznie używać API G2O.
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

    // ---- Dynamiczne wywołania Squirrel (dla warstwy typowanej i ScriptingApi) ----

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

    /// <summary>Zatrzymanie trybu: anuluje async i timery, usuwa handlery G2O, zwalnia referencje Squirrel.</summary>
    internal void Dispose()
    {
        if (disposed) return;
        CheckThread();
        scheduler.LeaveContext();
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
