using GothicOnline;

namespace BridgeTests;

public sealed class TypedContractGamemode : IGamemode
{
    private Server server = null!;
    private Player player = null!;
    private Player originalPlayer = null!;
    private Npc npc = null!;
    private CharacterDamagedEvent? retainedDamage;
    private int commands;

    public void Start(Server server)
    {
        this.server = server;
        Throws<ArgumentOutOfRangeException>(() => _ = new PlayerId(-1));
        Throws<ArgumentOutOfRangeException>(() => _ = new NpcId(-1));
        Throws<ArgumentOutOfRangeException>(() => _ = new Position(float.NaN, 0, 0));
        Throws<ArgumentOutOfRangeException>(() => _ = new Distance(-1));
        Throws<ArgumentOutOfRangeException>(() => _ = new Proficiency(101));
        Throws<ArgumentOutOfRangeException>(() => _ = ColorRgb.FromRgb(256, 0, 0));
        Throws<InvalidOperationException>(() => _ = default(ItemInstance).Value);
        Throws<ArgumentException>(() => _ = new NpcInstance("bad\0name"));
        Equal(WorldName.NewWorld, new WorldName("newworld/newworld.zen"));
        Equal(new Angle(350), new Angle(-10));
        Equal(new Distance(200), Distance.FromMeters(2));
        Throws<ArgumentException>(() => server.Events.PlayerCommand.Subscribe(async _ => await Task.Yield()));
        Throws<ArgumentOutOfRangeException>(() => server.Events.PlayerCommand.Subscribe(_ => { }, int.MaxValue));
        Throws<ArgumentException>(() => server.Post(async _ => await Task.Yield()));

        player = originalPlayer = server.Players.Get(new PlayerId(0));
        Equal(new PlayerId(0), player.Id);
        Equal(1, server.Players.Count);
        player.Position = new Position(1, 2, 3);
        Equal(new Position(1, 2, 3), player.Position);
        Throws<ArgumentOutOfRangeException>(() => player.Health = -1);
        Throws<ArgumentOutOfRangeException>(() => player.Inventory.Give(new ItemInstance("ITMW_SCHWERT1"), 0));
        Throws<ArgumentOutOfRangeException>(() => player.SetRespawnDelay(TimeSpan.FromMilliseconds(1000)));
        Throws<ArgumentOutOfRangeException>(() => player.SetRespawnDelay(TimeSpan.FromTicks(10010001)));
        Task.Run(() => Throws<InvalidOperationException>(() => _ = player.Health)).GetAwaiter().GetResult();

        Npc? destructionSnapshot = null;
        server.Events.NpcDestroyed.Subscribe(e =>
        {
            destructionSnapshot = e.Npc;
            Check(server.Npcs.Find(e.Npc.Id) is null, "Destroyed NPC remained in the native collection.");
        }, 1);
        server.Events.NpcDestroyed.Subscribe(e =>
            Check(ReferenceEquals(destructionSnapshot, e.Npc), "Subscribers received different destruction generations."), 2);
        Npc oldNpc = server.Npcs.Create("Old", NpcInstance.Hero);
        NpcId oldId = oldNpc.Id;
        oldNpc.Destroy();
        Check(!oldNpc.IsValid, "Destroy did not invalidate the NPC.");
        npc = server.Npcs.Create("New", NpcInstance.Hero);
        Equal(oldId, npc.Id); // Mock G2O reuses the freed numeric id.
        Check(!ReferenceEquals(oldNpc, npc), "An old NPC reference was reused.");
        Throws<ObjectDisposedException>(() => oldNpc.Health = 20);
        Throws<ObjectDisposedException>(oldNpc.Destroy);
        Throws<ArgumentException>(() => npc.AttackMelee(npc));
        Throws<ArgumentOutOfRangeException>(() => npc.AttackMelee(player, (MeleeAttack)999));
        npc.AttackMelee(player, MeleeAttack.Forward);

        server.Events.PlayerCommand.Subscribe(e =>
        {
            Equal("/test", e.Command); Equal("params", e.Parameters);
            Check(ReferenceEquals(player, e.Player), "Command decoded a different player connection.");
            commands++;
        });
        server.Events.CharacterDamaged.Subscribe(e =>
        {
            Check(ReferenceEquals(player, e.Victim) && ReferenceEquals(npc, e.Attacker), "Damage actor types were not decoded.");
            Equal(40, e.Amount);
            Equal(new ItemInstance("ITMW_SCHWERT1"), e.Description.Weapon!.Value);
            retainedDamage = e;
            e.Amount = 15;
            server.Scripting.Call("fireNested");
            e.Cancel();
            server.Scripting.Call("mark", "damage");
        });
        server.Scripting.Subscribe("nested", _ => Throws<InvalidOperationException>(() => retainedDamage!.Cancel()));
        server.Scripting.Subscribe("afterDamage", _ =>
        {
            Equal(15, retainedDamage!.Description.Amount);
            Throws<InvalidOperationException>(() => retainedDamage.Cancel());
            Throws<InvalidOperationException>(() => retainedDamage.Amount = 10);
            Equal(1, commands);
            server.Scripting.Call("mark", "afterDamage");
        });
        server.Events.PlayerDisconnected.Subscribe(e =>
        {
            Check(ReferenceEquals(e.Player, originalPlayer), "Disconnect decoded a different connection.");
            Equal(DisconnectReason.Disconnected, e.Reason);
            Check(server.Players.Find(e.Player.Id) is null, "Disconnected player remained native-connected.");
        });
        server.Events.PlayerDisconnected.Subscribe(e =>
            Check(ReferenceEquals(e.Player, originalPlayer), "Subscribers received different disconnect generations."));
        server.Scripting.Subscribe("afterDisconnect", _ =>
        {
            Check(!originalPlayer.IsValid, "Disconnected player remained valid.");
            Throws<ObjectDisposedException>(() => originalPlayer.Health.ToString());
            server.Scripting.Call("mark", "disconnected");
        });
        server.Events.PlayerJoined.Subscribe(e =>
        {
            Check(!ReferenceEquals(originalPlayer, e.Player), "Reconnect reused the old object.");
            Check(!originalPlayer.IsValid && e.Player.IsValid, "Connection generations are not isolated.");
            player = e.Player;
            server.Scripting.Call("mark", "reconnected");
        });
        server.Scripting.Subscribe("checkJoinOrder", _ =>
        {
            Check(player.IsValid && ReferenceEquals(player, server.Players.Get(player.Id)), "Joined player was replaced by the SDK's own join handler.");
            server.Scripting.Call("mark", "joinOrder");
        });
        server.Scripting.Subscribe("verifyClock", _ =>
        {
            Equal(TimeSpan.FromMilliseconds(32), server.Clock.Delta);
            server.Scripting.Call("mark", "clock");
        });
        server.Scripting.Call("mark", "started");
    }

    public void Stop() { if (npc?.IsValid == true) npc.Destroy(); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Equal<T>(T expected, T actual)
    { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}."); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
