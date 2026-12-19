using GothicOnline;
using GothicOnline.Api;

namespace BridgeTests;

/// <summary>
/// Realistic AI load (tests/native/npc-load.nut): 100 NPCs and 32 players read every think, as BotArena does.
/// Compares the per-call API with one native batch, to decide whether an NPC snapshot API is worth adding.
/// </summary>
public sealed class NpcLoadBenchmark : IGamemode
{
    public void Start(Server server)
    {
        var all = Enumerable.Range(0, 500).Select(_ => server.Npcs.Create("Bot", NpcInstance.Hero)).ToArray();
        var npcs = all[..100];
        var players = server.Players.ToArray();
        float sink = 0;

        // What an AI think reads per NPC today: alive, host, position, queue, weapon mode.
        BridgeBenchmark.Measure(server, "AI think: 100 NPC x 5 reads (per call)", 300, () =>
        {
            foreach (Npc npc in npcs)
            {
                if (npc.IsDead || npc.Host is null) continue;
                sink += npc.Position.X + npc.Actions.Count + (int)npc.WeaponMode;
            }
        });
        int[] columns = [ApiBindingIds.IsPlayerDead, ApiBindingIds.GetNpcHostPlayer, ApiBindingIds.GetPlayerPositionValue,
            ApiBindingIds.GetNpcActionsCount, ApiBindingIds.GetPlayerWeaponMode];
        int[] ids = npcs.Select(n => n.Id.Value).ToArray();
        var runtime = server.Api.Runtime;
        BridgeBenchmark.Measure(server, "AI think: 100 NPC x 5 reads (one batch)", 300, () =>
        {
            object?[] raw = runtime.Batch(columns, ids);
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    int row = i * columns.Length;
                    if (runtime.Decode<bool>(raw[row]) || runtime.Decode<PlayerId?>(raw[row + 1]) is null) continue;
                    sink += runtime.Decode<Vec3Value?>(raw[row + 2])!.Value.X + runtime.Decode<int>(raw[row + 3]) + runtime.Decode<int>(raw[row + 4]);
                }
            }
            finally { ApiRuntime.Release(raw); }
        });
        BridgeBenchmark.Measure(server, "AI think: server.Npcs.Snapshot() (100 NPC)", 300, () =>
        {
            foreach (NpcState state in server.Npcs.Snapshot(npcs))
                if (!state.IsDead && state.Host is not null) sink += state.Position.X + state.PendingActions + (int)state.WeaponMode;
        });
        BridgeBenchmark.Measure(server, "AI think: server.Npcs.Snapshot() (500 NPC)", 300, () =>
        {
            foreach (NpcState state in server.Npcs.Snapshot(all))
                if (!state.IsDead && state.Host is not null) sink += state.Position.X + state.PendingActions + (int)state.WeaponMode;
        });
        var run = new AnimationName("S_RUNL");
        // AI writes: position, angle and animation for every NPC (300 calls per think).
        BridgeBenchmark.Measure(server, "AI writes: 100 NPC x 3 (per call)", 300, () =>
        {
            foreach (Npc npc in npcs) { npc.Position = new Position(1, 2, 3); npc.SetAngle(new Angle(90), false); npc.PlayAnimation(run); }
        });
        BridgeBenchmark.Measure(server, "players: 32 x Snapshot (batch)", 300, () => sink += server.Snapshot(players).Count);
        BridgeBenchmark.Measure(server, "Squirrel only: same 500 NPC reads", 1, () => sink += (float)server.Scripting.Call<double>("squirrelNpcLoop", 300), 300);
        server.Log($"npc-load checksum {sink}");
        foreach (Npc npc in all) npc.Destroy();
    }
}
