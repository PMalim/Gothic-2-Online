using GothicOnline;
using GothicOnline.Api;

namespace BridgeTests;

/// <summary>Times the stages of one bridge call separately (allocation, native round trip, decoding).</summary>
public sealed class BridgeProfile : IGamemode
{
    public void Start(Server server)
    {
        const int n = 50000;
        var runtime = server.Api.Runtime;
        int connected = ApiBindingIds.IsPlayerConnected;
        object?[] args = [connected, 0];
        long sink = 0;
        BridgeBenchmark.Measure(server, "stage: new ValueBuffer + Values(2 ints)", n, () =>
        {
            unsafe { using var buffer = ValueBuffer.Rent(server); sink += (long)buffer.Values(args); }
        });
        BridgeBenchmark.Measure(server, "stage: Server.Invoke(Binding) raw", n, () => sink += server.Invoke(Operation.Binding, 0, null, args) is bool b && b ? 1 : 0);
        BridgeBenchmark.Measure(server, "stage: Runtime.Invoke<bool> (encode+decode)", n, () => sink += runtime.Invoke<bool>(connected, null, [new PlayerId(0)]) ? 1 : 0);
        BridgeBenchmark.Measure(server, "stage: Decode<int>", n, () => sink += runtime.Decode<int>(16L));
        BridgeBenchmark.Measure(server, "stage: Decode<bool>", n, () => sink += runtime.Decode<bool>(true) ? 1 : 0);
        BridgeBenchmark.Measure(server, "stage: Decode<WorldName?>", n, () => sink += runtime.Decode<WorldName?>(@"NEWWORLD\NEWWORLD.ZEN")!.Value.Value.Length);
        object?[] vec = [1.0, 2.0, 3.0];
        BridgeBenchmark.Measure(server, "stage: Decode<Vec3Value?>", n, () => sink += (long)runtime.Decode<Vec3Value?>(vec)!.Value.X);
        var players = server.Players.ToArray();
        BridgeBenchmark.Measure(server, "stage: server.Players enumeration (16)", 2000, () => sink += server.Players.Count);
        BridgeBenchmark.Measure(server, "stage: Snapshot(16 cached players)", 2000, () => sink += server.Snapshot(players).Count);
        int[] one = [ApiBindingIds.GetPlayerHealth];
        int[] ids = players.Select(p => p.Id.Value).ToArray();
        BridgeBenchmark.Measure(server, "stage: raw Batch 1 getter x 16", 2000, () => { var r = runtime.Batch(one, ids); sink += r.Length; ApiRuntime.Release(r); });
        int[] seven = [ApiBindingIds.IsPlayerSpawned, ApiBindingIds.IsPlayerDead, ApiBindingIds.GetPlayerHealth, ApiBindingIds.GetPlayerMaxHealth,
            ApiBindingIds.GetPlayerPositionValue, ApiBindingIds.GetPlayerWorld, ApiBindingIds.GetPlayerVirtualWorld];
        BridgeBenchmark.Measure(server, "stage: raw Batch 7 getters x 16", 2000, () => { var r = runtime.Batch(seven, ids); sink += r.Length; ApiRuntime.Release(r); });
        server.Log($"profile checksum {sink}");
    }
}
