using GothicOnline;

namespace BridgeTests;

/// <summary>Native watchdog/statistics, csharpCall exports and native event filters (tests/native/devtools.nut).</summary>
public sealed class DevToolsGamemode : IGamemode
{
    private Server server = null!;
    private Player player = null!;
    private Player second = null!;
    private int onlyFirst, throttled, ticks;

    public void Start(Server server)
    {
        this.server = server;
        player = server.Players.Get(new PlayerId(0));
        second = server.Players.Get(new PlayerId(1));

        // 1. Watchdog: handlers that are slow / "hang" (thresholds set by the script).
        server.Scripting.Subscribe("slowHandler", _ => Thread.Sleep(60));
        server.Scripting.Subscribe("hangHandler", _ => Thread.Sleep(700));
        server.Scripting.Subscribe("checkDump", e =>
        {
            string path = e.Get<string>(0);
            Check(File.Exists(path) && new FileInfo(path).Length > 1024 * 1024, "watchdog dump file");
            File.Delete(path);
            Mark("dump");
        });

        // 2. csharpCall.
        server.Exports.Register(this);
        Throws<ArgumentException>(() => server.Exports.Register(this));

        // 3. Native filters.
        Throws<ArgumentException>(() => server.Events.Tick.Subscribe(_ => { }, filter: EventFilter.For(player)));
        Throws<ArgumentException>(() => server.Events.GameTimeChanged.Subscribe(_ => { }, filter: EventFilter.For(player)));
        Throws<ArgumentOutOfRangeException>(() => EventFilter.Throttle(TimeSpan.Zero));
        server.Events.HealthChanged.Subscribe(_ => onlyFirst++, filter: EventFilter.For(player));
        server.Events.HealthChanged.Subscribe(_ => throttled++, filter: EventFilter.Throttle(TimeSpan.FromSeconds(30)));
        server.Events.Tick.Subscribe(_ => ticks++, filter: EventFilter.Throttle(TimeSpan.FromSeconds(30)));
        server.Scripting.Subscribe("checkFilters", _ =>
        {
            Check(onlyFirst == 3, $"character filter: {onlyFirst} (expected 3)");
            Check(throttled == 2, $"throttle per character: {throttled} (expected 2)");
            Check(ticks == 1, $"tick throttle: {ticks} (expected 1)");
            Mark("filters");
        });
        Mark("started");
    }

    [ScriptExport("add")]
    private int Add(int a, int b = 10) => a + b;
    [ScriptExport("health")]
    private int Health(Player target) => target.Health;
    [ScriptExport("describe")]
    private object Describe(Character who, Position at) => new Dictionary<string, object?>
    {
        ["id"] = who, ["distance"] = at.DistanceTo(new Position(0, 0, 0)).Centimeters, ["tags"] = new[] { "a", "b" },
    };
    [ScriptExport("fail")]
    private void Fail() => throw new InvalidOperationException("boom from C#");

    private void Mark(string name) => server.Scripting.Call("mark", name);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
