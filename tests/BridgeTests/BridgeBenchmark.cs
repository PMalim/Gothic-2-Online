using System.Diagnostics;
using GothicOnline;
using GothicOnline.Api;

namespace BridgeTests;

/// <summary>Prints the cost of common bridge operations (tests/native/bridge-benchmark.nut). Never fails on timing.</summary>
public sealed class BridgeBenchmark : IGamemode
{
    private const int Iterations = 20000;
    private const int EventIterations = 5000;

    public void Start(Server server)
    {
        Player player = server.Players.Get(new PlayerId(0));
        var api = server.Api;
        var id = new EntityId(0);
        float sink = 0;

        Measure(server, "Squirrel only: getPlayerPosition + x,y,z", 1, () => sink += (float)server.Scripting.Call<double>("squirrelPositionLoop", Iterations), Iterations);
        Measure(server, "Api.Shared.GetMaxSlots (int)", Iterations, () => sink += api.Shared.GetMaxSlots());
        Measure(server, "player.Health (int)", Iterations, () => sink += player.Health);
        Measure(server, "player.Position (Vec3)", Iterations, () => sink += player.Position.X);
        Measure(server, "Api.Server.GetPlayerPosition + X,Y,Z", Iterations, () =>
        {
            using Vec3 p = api.Server.GetPlayerPosition(id)!;
            sink += p.X + p.Y + p.Z;
        });
        Measure(server, "player.Chunk (Vec2i)", Iterations, () => sink += player.Chunk.X);
        Measure(server, "player.NameColor (Color)", Iterations, () => sink += player.NameColor.R);
        Measure(server, "server.Time ({day,hour,min})", Iterations, () => sink += server.Time.Hour);

        // AI-style read: every connected player's state, as BotArena does each think.
        Measure(server, "16 players: enumerate + 6 reads each", 1000, () =>
        {
            foreach (Player p in server.Players)
                if (p.IsSpawned && !p.IsDead && p.World == WorldName.NewWorld && p.VirtualWorld == VirtualWorldId.Default)
                    sink += p.Position.X + p.Health;
        });
        Measure(server, "16 players: server.Snapshot (batch)", 1000, () =>
        {
            foreach (CharacterState s in server.Snapshot(server.Players))
                if (s.Exists && s.IsSpawned && !s.IsDead && s.World == WorldName.NewWorld && s.VirtualWorld == VirtualWorldId.Default)
                    sink += s.Position.X + s.Health;
        });

        // Events: 4 typed subscribers on the same event; us per native emission.
        var subscriptions = new List<IDisposable>();
        for (int i = 0; i < 4; i++)
        {
            subscriptions.Add(server.Events.HealthChanged.Subscribe(e => sink += e.Current));
            subscriptions.Add(server.Events.ChunkChanged.Subscribe(e => sink += e.Chunk.X));
        }
        server.Log($"BENCH native handlers for 4 subscriptions: onPlayerChangeHealth={server.Scripting.Call<int>("nativeHandlers", "onPlayerChangeHealth")}");
        Measure(server, "event onPlayerChangeHealth, 4 subscribers", 1, () => server.Scripting.Call("emitLoop", "onPlayerChangeHealth", EventIterations), EventIterations);
        Measure(server, "event onPlayerChangeChunk (Vec2i), 4 subs", 1, () => server.Scripting.Call("emitLoop", "onPlayerChangeChunk", EventIterations), EventIterations);
        foreach (var subscription in subscriptions) subscription.Dispose();
        server.Log($"benchmark checksum {sink}");
    }


    internal static void Measure(Server server, string name, int calls, Action action, int operations = 0)
    {
        operations = operations == 0 ? calls : operations;
        for (int i = 0; i < Math.Min(calls, 200); i++) action(); // warm-up / JIT
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < calls; i++) action();
        double micro = Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000 / operations;
        double bytes = (double)(GC.GetAllocatedBytesForCurrentThread() - allocated) / operations;
        server.Log($"BENCH {name,-45} {micro,8:F2} us/op {bytes,10:F2} B/op");
    }
}
