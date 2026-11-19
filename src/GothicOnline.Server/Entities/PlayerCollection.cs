using System.Collections;

namespace GothicOnline;

/// <summary>Aktualnie poĹ‚Ä…czeni gracze. Enumeracja tworzy migawkÄ™; PlayerId nie moĹĽe byÄ‡ zastÄ…pione NpcId.</summary>
public sealed class PlayerCollection : IReadOnlyCollection<Player>
{
    private readonly Server server;
    private readonly Dictionary<int, Player> players = [];
    private readonly LifecycleSnapshots<Player> disconnecting = new();
    internal PlayerCollection(Server server) => this.server = server;
    internal Player Attach(int id, bool newConnection = false)
    {
        Validate.Range(id, 0, server.MaxSlots - 1);
        if (players.TryGetValue(id, out var existing))
        {
            // A new connection replaces the previous generation - but an object created in this same server frame
            // already belongs to it: G2O may run a gamemode's onPlayerJoin handler before the SDK's own one.
            if (existing.IsValid && (!newConnection || existing.CreatedFrame == server.Clock.Frame)) return existing;
            existing.Invalidate();
        }
        return players[id] = new Player(server, new PlayerId(id));
    }
    internal void Retire(int id, Player? expected = null)
    {
        if (players.TryGetValue(id, out var player) && (expected is null || ReferenceEquals(player, expected)))
        { player.Invalidate(); players.Remove(id); }
    }
    internal void BeginDisconnect(int id) => disconnecting.Push(id, Attach(id));
    internal Player Disconnecting(int id) => disconnecting.Peek(id) ?? Attach(id);
    internal void EndDisconnect(int id) { if (disconnecting.Pop(id) is { } player) Retire(id, player); }
    internal void InvalidateAll() { foreach (var player in players.Values) player.Invalidate(); players.Clear(); }
    public Player? Find(PlayerId id)
    {
        server.CheckThread();
        if (id.Value >= server.MaxSlots || !server.Call<bool>("isPlayerConnected", id.Value)) { Retire(id.Value); return null; }
        return Attach(id.Value);
    }
    public Player Get(PlayerId id) => Find(id) ?? throw new KeyNotFoundException($"Player {id} is not connected.");
    private int[]? slotIds;
    private static readonly int[] ConnectedColumn = [Api.ApiBindingIds.IsPlayerConnected];
    private Player[] Snapshot()
    {
        server.CheckThread();
        // All slots are checked by the native module in one bridge round trip.
        slotIds ??= Enumerable.Range(0, server.MaxSlots).ToArray();
        object?[] connected = server.Api.Runtime.Batch(ConnectedColumn, slotIds);
        try
        {
            for (int id = 0; id < slotIds.Length; id++)
            {
                if (server.Api.Runtime.Decode<bool>(connected[id])) Attach(id);
                else Retire(id);
            }
        }
        finally { Api.ApiRuntime.Release(connected); }
        return players.Values.OrderBy(player => player.Id.Value).ToArray();
    }
    public int Count => Snapshot().Length;
    public IEnumerator<Player> GetEnumerator() => ((IEnumerable<Player>)Snapshot()).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
