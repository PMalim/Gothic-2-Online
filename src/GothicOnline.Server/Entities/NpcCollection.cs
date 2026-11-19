using System.Collections;

namespace GothicOnline;

/// <summary>NPC znane SDK przez Create, Find lub zdarzenia natywne.</summary>
public sealed class NpcCollection : IReadOnlyCollection<Npc>
{
    private readonly Server server;
    private readonly Dictionary<int, Npc> npcs = [];
    private readonly LifecycleSnapshots<Npc> destroying = new();
    internal NpcCollection(Server server) => this.server = server;
    internal Npc Attach(int id, bool newEntity = false)
    {
        if (id < server.MaxSlots) throw new GothicApiContractException($"NPC id {id} overlaps player slots.");
        if (npcs.TryGetValue(id, out var existing))
        {
            // Same rule as players: an object created in this frame already is the new entity (handler order).
            if (existing.IsValid && (!newEntity || existing.CreatedFrame == server.Clock.Frame)) return existing;
            existing.Invalidate();
        }
        return npcs[id] = new Npc(server, new NpcId(id));
    }
    internal void Retire(int id, Npc? expected = null)
    {
        if (npcs.TryGetValue(id, out var npc) && (expected is null || ReferenceEquals(npc, expected)))
        {
            npc.Invalidate(); npcs.Remove(id);
        }
    }
    internal void InvalidateAll() { foreach (var npc in npcs.Values) npc.Invalidate(); npcs.Clear(); }
    internal void BeginDestroy(int id) => destroying.Push(id, Attach(id));
    internal Npc Destroying(int id) => destroying.Peek(id) ?? Attach(id);
    internal void EndDestroy(int id) { if (destroying.Pop(id) is { } npc) Retire(id, npc); }
    public Npc Create(string name, NpcInstance instance)
    {
        server.CheckThread();
        int id = server.Call<int>("createNpc", Validate.Text(name), instance.Value);
        if (id == -1) throw new GothicApiException($"G2O could not create NPC '{name}' ({instance}).");
        return Attach(id);
    }
    public Npc? Find(NpcId id)
    {
        server.CheckThread();
        if (id.Value < server.MaxSlots || !server.Call<bool>("isPlayerConnected", id.Value) || !server.Call<bool>("isNpc", id.Value))
        { Retire(id.Value); return null; }
        return Attach(id.Value);
    }
    public Npc Get(NpcId id) => Find(id) ?? throw new KeyNotFoundException($"NPC {id} does not exist.");
    /// <summary>Unikalny typ G2O przypisany klasie akcji (porównuj z NpcActionDispatched/Completed i Actions.IsQueued).</summary>
    public Api.NpcActionType ActionTypeOf(Api.NpcAction action)
    {
        server.CheckThread();
        ArgumentNullException.ThrowIfNull(action);
        return server.Api.Server.GetNpcActionType(action.Definition);
    }
    private static readonly int[] StateColumns =
    [
        Api.ApiBindingIds.IsPlayerDead, Api.ApiBindingIds.GetNpcHostPlayer, Api.ApiBindingIds.GetPlayerPositionValue,
        Api.ApiBindingIds.GetNpcActionsCount, Api.ApiBindingIds.GetPlayerWeaponMode, Api.ApiBindingIds.GetPlayerHealth,
        Api.ApiBindingIds.GetPlayerMaxHealth,
    ];
    /// <summary>
    /// Stan NPC do pętli AI: 7 odczytów na NPC (śmierć, host, pozycja, kolejka akcji, tryb broni, zdrowie) wykonuje
    /// moduł natywny w jednym przejściu przez most. Bez argumentu — wszystkie NPC znane SDK.
    /// Pomiar (100 NPC, mock): ~95 µs zamiast ~330 µs przy osobnych wywołaniach.
    /// </summary>
    public IReadOnlyList<NpcState> Snapshot(IEnumerable<Npc>? npcs = null)
    {
        server.CheckThread();
        Npc[] list = npcs is null ? this.npcs.Values.ToArray() : npcs as Npc[] ?? npcs.ToArray();
        foreach (Npc npc in list)
        {
            ArgumentNullException.ThrowIfNull(npc, nameof(npcs));
            npc.EnsureUsable(server);
        }
        if (list.Length == 0) return [];
        var runtime = server.Api.Runtime;
        object?[] raw = runtime.Batch(StateColumns, Array.ConvertAll(list, npc => npc.NativeId));
        try
        {
            var states = new NpcState[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                int row = i * StateColumns.Length;
                Api.Vec3Value? position = runtime.Decode<Api.Vec3Value?>(raw[row + 2]);
                int? health = runtime.Decode<int?>(raw[row + 5]);
                PlayerId? host = runtime.Decode<PlayerId?>(raw[row + 1]);
                states[i] = new NpcState(list[i], position is not null && health is not null, runtime.Decode<bool>(raw[row]),
                    host is { } id ? server.Players.Attach(id.Value) : null,
                    position is { } p ? Character.ToPosition(p) : default, runtime.Decode<int>(raw[row + 3]),
                    runtime.Decode<WeaponMode>(raw[row + 4]), health ?? 0, runtime.Decode<int?>(raw[row + 6]) ?? 0);
            }
            return states;
        }
        finally { Api.ApiRuntime.Release(raw); }
    }
    public int Count { get { server.CheckThread(); return npcs.Count; } }
    public IEnumerator<Npc> GetEnumerator() { server.CheckThread(); return ((IEnumerable<Npc>)npcs.Values.ToArray()).GetEnumerator(); }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
