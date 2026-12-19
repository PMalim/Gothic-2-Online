using GothicOnline;
using GothicOnline.Api;

namespace BridgeTests;

/// <summary>Exercises the complete object-oriented SDK layer against tests/native/typed-full.nut.</summary>
public sealed class FullTypedGamemode : IGamemode
{
    private Server server = null!;
    private Player player = null!;
    private Player second = null!;
    private Npc npc = null!;
    private readonly List<object> events = [];
    private readonly List<IDisposable> subscriptions = [];
    private int extraHealthCalls;
    private IDisposable? failingHealth, countingHealth;

    public void Start(Server server)
    {
        this.server = server;
        player = server.Players.Get(new PlayerId(0));
        second = server.Players.Get(new PlayerId(1));
        npc = server.Npcs.Create("Guard", NpcInstance.Hero);

        Stats(); Appearance(); Equipment(); Admin(); Npcs(); World(); GroundItems();
        Events();
        server.Scripting.Call("mark", "started");
    }

    private void Result(string function, object? value) => server.Scripting.Call("setResult", function, value);
    private void ResultObject(string function, string className, params object?[] arguments)
    {
        using var value = server.Scripting.Create(className, arguments);
        Result(function, value);
    }
    private void Called(string text) => Check(server.Scripting.Call<bool>("called", text), "Missing native call: " + text);

    private void Stats()
    {
        Result("getPlayerMana", 50); Equal(50, player.Mana);
        player.Mana = 30; Called("setPlayerMana(0,30)");
        Throws<ArgumentOutOfRangeException>(() => player.Mana = -1);
        player.MaxMana = 90; Called("setPlayerMaxMana(0,90)");
        player.Dexterity = 40; Called("setPlayerDexterity(0,40)");
        Result("getPlayerMagicLevel", 6); Equal(6, npc.MagicLevel);
        Result("getPlayerSkillWeapon", 60); Equal(new Proficiency(60), player.GetWeaponSkill(WeaponSkill.TwoHanded));
        Called("getPlayerSkillWeapon(0,72)");
        Result("getPlayerProtection", 25); Equal(25, player.GetProtection(DamageType.Fire)); Called("getPlayerProtection(0,33)");
        player.SetTalent(Talent.ValueSmith, 1); Called("setPlayerTalent(0,112,1)");
        player.SetContext(PlayerContext.Equipment, 4); Called("setPlayerContext(0,61,4)");
        Result("getPlayerHealth", null); Result("getPlayerMana", null);
        Throws<GothicApiException>(() => _ = player.Mana); // null = native object missing
        Result("isPlayerUnconscious", true); Check(npc.IsUnconscious, "Unconscious state lost.");
        Result("getPlayerRespawnTime", 0); Check(player.GetRespawnDelay() is null, "Respawn 0 should mean disabled.");
        Result("getPlayerRespawnTime", 5000); Equal(TimeSpan.FromSeconds(5), player.GetRespawnDelay());
        player.Unspawn(); Called("unspawnPlayer(0)");
        npc.Respawn(); Called("respawnPlayer(16)");
        player.WeaponMode = WeaponMode.OneHandedSword; Called("setPlayerWeaponMode(0,83)");
    }

    private void Appearance()
    {
        ResultObject("getPlayerColor", "Color", 255, 10, 0);
        Equal(new ColorRgb(255, 10, 0), player.NameColor);
        player.NameColor = ColorRgb.Gold; Called("setPlayerColor(0,255,220,120)");
        ResultObject("getPlayerChunk", "Vec2i", 2, -3);
        Equal(new ChunkIndex(2, -3), player.Chunk);
        ResultObject("getPlayerAtVector", "Vec3", 0.0, 0.0, 1.0);
        Equal(new Position(0, 0, 1), player.Facing);
        // Native module checks: wrong class instance, record without its fields, array of records.
        ResultObject("getPlayerCameraPosition", "Color", 1, 2, 3);
        ThrowsWith<GothicApiException>("unexpected class", () => server.Api.Server.GetPlayerCameraPosition(new EntityId(0)));
        ThrowsWith<GothicApiException>("Record field is missing: x", () => _ = player.CameraPosition);
        Result("getPlayerFaceAnis", new object?[] {
            new Dictionary<string, object?> { ["aniName"] = "S_FRIENDLY", ["layer"] = 1 },
            new Dictionary<string, object?> { ["aniName"] = "VISEME", ["layer"] = 2 } });
        Equal(new[] { new FaceAnimation(new AnimationName("S_FRIENDLY"), 1), new FaceAnimation(new AnimationName("VISEME"), 2) },
            player.FaceAnimations.ToArray());
        Result("getPlayerAngle", 370.0); Equal(new Angle(10), player.Angle);
        player.Fatness = 1.5f; Called("setPlayerFatness(0,1.5)");
        Throws<ArgumentOutOfRangeException>(() => player.Fatness = float.NaN);
        player.SetVisual(new PlayerVisual("HUM_BODY_NAKED0", 8, "HUM_HEAD_PONY", 18, 0, 1), new ItemInstance("itar_pal_h"));
        Called("setPlayerVisual(0,HUM_BODY_NAKED0,8,HUM_HEAD_PONY,18,0,1,ITAR_PAL_H)");
        Result("getPlayerOverlays", new object?[] { "HUMANS_MILITIA.MDS" });
        Equal(new MdsName("HUMANS_MILITIA.MDS"), player.Overlays.Single());
        Result("getPlayerAni", null); Check(player.CurrentAnimation is null, "Missing animation should be null.");
        player.StopAnimation(new AnimationName("T_STAND_2_SIT")); Called("stopAni(0,T_STAND_2_SIT)");
        player.IsInvisible = true; Called("setPlayerInvisible(0,true)");
        player.StreamRadius = new Distance(5000); Called("setPlayerStreamRadius(0,5000)");
        Throws<ArgumentOutOfRangeException>(() => player.StreamRadius = new Distance(20000));
        player.ChangeWorld(new WorldName("addon/addonworld.zen"), new WaypointName("START"));
        Called("setPlayerWorld(0,ADDON\\ADDONWORLD.ZEN,START)");
    }

    private void Equipment()
    {
        Result("getPlayerArmor", "ITAR_PAL_H"); Equal(new ItemInstance("ITAR_PAL_H"), player.Equipment.Armor!.Value);
        Result("getPlayerRing", null); Check(player.Equipment.GetRing(Hand.Right) is null, "Empty ring should be null.");
        Called("getPlayerRing(0,51)");
        Throws<ArgumentOutOfRangeException>(() => player.Equipment.GetSpell(7));
        player.Inventory.Remove(new ItemInstance("ITFO_APPLE"), 2); Called("removeItem(0,ITFO_APPLE,2)");
        Throws<ArgumentOutOfRangeException>(() => player.Inventory.Remove(new ItemInstance("ITFO_APPLE"), 0));
        player.Inventory.Equip(new ItemInstance("ITRU_FIREBOLT"), 2); Called("equipItem(0,ITRU_FIREBOLT,2)");
        player.Inventory.Use(new ItemInstance("ITPO_HEALTH_01")); Called("useItem(0,ITPO_HEALTH_01)");
        player.ReadySpell(2, 10); Called("readySpell(0,2,10)");
        Result("hitPlayer", true); Check(npc.Hit(player), "Hit result lost."); Called("hitPlayer(16,0)");
    }

    private void Admin()
    {
        Result("getPlayerPing", 42); Equal(TimeSpan.FromMilliseconds(42), player.Ping);
        Result("getPlayerSerial", "ABC"); Equal("ABC", player.Serial);
        second.Ban(TimeSpan.FromMinutes(30), "spam"); Called("ban(1,30,spam)");
        second.Ban(null); Called("ban(1,0,)");
        Throws<ArgumentOutOfRangeException>(() => second.Ban(TimeSpan.FromSeconds(30)));
        second.Kick("bye"); Called("kick(1,bye)");
        player.SendPlayerMessage(second, ColorRgb.White, "hej"); Called("sendPlayerMessageToPlayer(1,0,255,255,255,hej)");
        using (var packet = new Packet(server))
        {
            player.Send(packet); Called("packet.send(0,77)");
            server.Broadcast(packet, PacketReliability.Reliable); Called("packet.sendToAll(76)");
        }
        Result("getPlayerFocus", 16); Check(ReferenceEquals(npc, player.Focus), "Focus should resolve the tracked NPC.");
        Result("getPlayerFocus", -1); Check(player.Focus is null, "Focus -1 should be null.");
        Result("getStreamedPlayersByPlayer", new object?[] { 1, 16 });
        var streamed = player.StreamedCharacters;
        Check(ReferenceEquals(second, streamed[0]) && ReferenceEquals(npc, streamed[1]), "Streamed ids were not resolved to objects.");
    }

    private void Npcs()
    {
        Throws<ArgumentException>(() => npc.AttackRanged(npc));
        npc.AttackRanged(player); Called("npcAttackRanged(16,0,true)");
        npc.CastSpell(player, turn: false); Called("npcSpellCast(16,0,false)");
        Result("setNpcHostPlayer", true); Check(npc.SetHost(second), "Host change result lost."); Called("setNpcHostPlayer(16,1)");
        npc.SetHost(null); Called("setNpcHostPlayer(16,-1)");
        npc.UseClosestMob("BENCH", 1); Called("npcUseClosestMob(16,BENCH,1)");
        Result("getNpcLastActionId", 8); Equal(new NpcActionId(8), npc.Actions.LastId);
        Result("getNpcActions", null); Equal(0, npc.Actions.Entries.Count);
    }

    private void World()
    {
        Result("getServerDescription", "Description"); Equal("Description", server.Description);
        Result("setServerDescription", true); server.Description = "New description"; Called("setServerDescription(New description)");
        server.IsPublic = false; Called("setServerPublic(false)");
        Equal(new GameTime(21, 45), server.Time); Equal(3, server.Day);
        server.SetTime(new GameTime(6, 0), 4); Called("setTime(6,0,4)");
        Result("getDayLength", 3600000.0); Equal(TimeSpan.FromHours(1), server.DayLength);
        Result("addBan", true); Check(server.Bans.Add(new BanInfo(Name: "Griefer")), "Ban add result lost.");
        Throws<ArgumentException>(() => server.Bans.Add(new BanInfo(Reason: "no target")));
        Equal(new[] { "A", "WP_MIDDLE", "B" }, server.Waypoints.FindPath(WorldName.NewWorld, new WaypointName("A"), new WaypointName("B")).Select(w => w.Value).ToArray());
        // Batch: 7 getters x 2 characters in one bridge round trip.
        Result("isPlayerSpawned", true); Result("isPlayerDead", false); Result("getPlayerHealth", 70); Result("getPlayerMaxHealth", 100);
        ResultObject("getPlayerPosition", "Vec3", 1.0, 2.0, 3.0); Result("getPlayerWorld", "NEWWORLD\\NEWWORLD.ZEN"); Result("getPlayerVirtualWorld", 2);
        var states = server.Snapshot([player, npc]);
        Equal(2, states.Count);
        Check(ReferenceEquals(player, states[0].Character) && ReferenceEquals(npc, states[1].Character), "Snapshot order/identity.");
        Equal(new CharacterState(npc, true, true, false, 70, 100, new Position(1, 2, 3), WorldName.NewWorld, new VirtualWorldId(2)), states[1]);
        server.Scripting.Call("setSnapshotWorld", second.Id.Value, "World/R\u00E9serve.ZEN");
        var worlds = server.Snapshot([second, npc, second]);
        Equal(new WorldName("WORLD\\R\u00C9SERVE.ZEN"), worlds[0].World!.Value);
        Equal(WorldName.NewWorld, worlds[1].World!.Value);
        Equal(worlds[0], worlds[2]);
        server.Scripting.Call("setSnapshotWorld", second.Id.Value, null);
        Check(server.Snapshot([second])[0].World is null, "Missing world should be null.");
        Result("getPlayerHealth", null);
        Check(!server.Snapshot([npc])[0].Exists, "Missing native character should not exist.");
        Equal(70, states[1].Health); // Returned records remain valid after the next snapshot rents a buffer.
        Equal(0, server.Snapshot([]).Count);
        Equal(new[] { 0, 1 }, server.Players.Select(p => p.Id.Value).ToArray());
        // NPC batch: 7 getters per NPC in one round trip.
        Result("getPlayerHealth", 70); Result("getNpcHostPlayer", 1); Result("getNpcActionsCount", 2); Result("getPlayerWeaponMode", 83);
        var npcStates = server.Npcs.Snapshot();
        Equal(1, npcStates.Count);
        Check(ReferenceEquals(npc, npcStates[0].Npc) && ReferenceEquals(second, npcStates[0].Host) && npcStates[0].Exists && !npcStates[0].IsDead, "NPC snapshot identity/host.");
        Equal(new Position(1, 2, 3), npcStates[0].Position); Equal(2, npcStates[0].PendingActions); Equal(WeaponMode.OneHandedSword, npcStates[0].WeaponMode);
        Result("getNpcHostPlayer", -1);
        Check(server.Npcs.Snapshot([npc])[0].Host is null, "Host -1 should be null in the NPC snapshot.");
        Result("getPlayerPosition", null); Result("isPlayerDead", true);
        var missing = server.Npcs.Snapshot([npc])[0];
        Check(!missing.Exists && missing.IsDead && missing.Position == default && missing.Health == 70,
            "NPC with a missing position should keep the rest of its snapshot.");
        ResultObject("getPlayerPosition", "Vec3", 1.0, 2.0, 3.0); Result("isPlayerDead", false);
        Result("findNearbyPlayers2d", new object?[] { 16 });
        Check(ReferenceEquals(npc, server.FindNearby(new Position(0, 0, 0), Distance.FromMeters(10), WorldName.NewWorld, includeHeight: false).Single()),
            "Nearby ids were not resolved.");
    }

    private void GroundItems()
    {
        GroundItem item = server.GroundItems.Create(new ItemInstance("ITMI_GOLD"), new Position(10, 20, 30), WorldName.NewWorld, 100, new VirtualWorldId(1));
        Equal(new ItemInstance("ITMI_GOLD"), item.Instance); Equal(100, item.Amount); Equal(new Position(10, 20, 30), item.Position);
        Equal(new VirtualWorldId(1), item.VirtualWorld);
        item.Position = new Position(1, 1, 1); Equal(new Position(1, 1, 1), item.Snapshot().Position);
        Check(server.GroundItems.Find(item.Id) is not null, "Created ground item not found.");
        item.Destroy();
        Check(!item.Exists && server.GroundItems.Find(item.Id) is null, "Destroyed ground item still exists.");
        Throws<ObjectDisposedException>(() => _ = item.Amount);
        Throws<ArgumentOutOfRangeException>(() => server.GroundItems.Create(new ItemInstance("ITMI_GOLD"), default, WorldName.NewWorld, 0));
    }

    private void Events()
    {
        var e = server.Events;
        subscriptions.Add(e.CharacterDied.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.HealthChanged.Subscribe(x => events.Add(("hp", x))));
        subscriptions.Add(e.ManaChanged.Subscribe(x => events.Add(("mana", x))));
        subscriptions.Add(e.WeaponModeChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.EquipmentChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.FocusChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.NameColorChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.ChunkChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.WorldEntered.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.WorldChanging.Subscribe(x => { events.Add(x); x.Cancel(); }));
        subscriptions.Add(e.ItemTaken.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.SpellCast.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.CheatDetected.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.CharacterSpawningForPlayer.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.PacketReceived.Subscribe(x => events.Add(("packet", x.Player, x.Packet.ReadInt32()))));
        subscriptions.Add(e.GameTimeChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.NpcHostChanged.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.NpcActionCompleted.Subscribe(x => events.Add(x)));
        subscriptions.Add(e.BanAdding.Subscribe(x => events.Add(("ban", x.Ban.Name))));
        Throws<ArgumentException>(() => e.EquipmentChanged.Subscribe(async _ => await Task.Yield()));
        Equal(1, server.Scripting.Call<int>("handlerCount", "onPlayerEquipBelt"));
        // Same event + priority: one native handler shared by all subscribers; a failing one is isolated.
        failingHealth = e.HealthChanged.Subscribe(_ => throw new Exception("isolated test failure"));
        countingHealth = e.HealthChanged.Subscribe(_ => extraHealthCalls++);
        Equal(1, server.Scripting.Call<int>("handlerCount", "onPlayerChangeHealth"));
        server.Scripting.Subscribe("verifyEvents", _ => { VerifyEvents(); server.Scripting.Call("mark", "events"); });
    }

    private void VerifyEvents()
    {
        int i = 0;
        T Next<T>() => events[i++] is T value ? value : throw new Exception($"Event {i - 1}: expected {typeof(T).Name}, got {events[i - 1]}.");
        var died = Next<CharacterDiedEvent>(); Check(ReferenceEquals(player, died.Victim) && ReferenceEquals(npc, died.Killer), "Died actors.");
        Check(Next<CharacterDiedEvent>().Killer is null, "Killer -1 should be null.");
        var hp = Next<(string, StatChangedEvent)>().Item2; Equal(100, hp.Previous); Equal(40, hp.Current);
        Check(ReferenceEquals(npc, Next<(string, StatChangedEvent)>().Item2.Character), "Mana event NPC.");
        var mode = Next<WeaponModeChangedEvent>(); Equal(WeaponMode.None, mode.Previous); Equal(WeaponMode.OneHandedSword, mode.Current);
        Equal(new EquipmentChangedEvent(player, EquipmentSlot.Armor, new ItemInstance("ITAR_PAL_H")), Next<EquipmentChangedEvent>());
        Equal(new EquipmentChangedEvent(player, EquipmentSlot.Ring, null, Hand.Right), Next<EquipmentChangedEvent>());
        Equal(new EquipmentChangedEvent(player, EquipmentSlot.Spell, new ItemInstance("ITRU_FIREBOLT"), SpellSlot: 3), Next<EquipmentChangedEvent>());
        var focus = Next<FocusChangedEvent>(); Check(focus.Previous is null && ReferenceEquals(npc, focus.Current), "Focus actors.");
        Equal(new ColorRgb(255, 128, 0), Next<NameColorChangedEvent>().Color);
        Equal(new ChunkIndex(3, -4), Next<ChunkChangedEvent>().Chunk);
        Equal(WorldName.NewWorld, Next<WorldEnteredEvent>().World);
        var change = Next<WorldChangingEvent>(); Equal(new WaypointName("START"), change.StartPoint);
        Throws<InvalidOperationException>(change.Cancel); // only valid during its callback
        var taken = Next<ItemTakenEvent>().Item;
        Equal(new GroundItemId(9), taken.Id); Equal(3, taken.Amount); Equal(new Position(1, 2, 3), taken.Position); Equal(90f, taken.Rotation.Y);
        var spell = Next<SpellCastEvent>(); Equal(2, spell.Level);
        var cheat = Next<CheatDetectedEvent>(); Check(ReferenceEquals(second, cheat.Player) && cheat.Type == CheatType.SpeedHack, "Cheat mapping.");
        var spawn = Next<CharacterSpawningForPlayerEvent>(); Check(ReferenceEquals(player, spawn.Observer) && ReferenceEquals(npc, spawn.Character), "Spawn actors.");
        var packet = Next<(string, Player, int)>(); Check(ReferenceEquals(second, packet.Item2) && packet.Item3 == 321, "Packet payload.");
        Equal(new GameTimeChangedEvent(3, new GameTime(21, 45)), Next<GameTimeChangedEvent>());
        var host = Next<NpcHostChangedEvent>(); Check(ReferenceEquals(second, host.Current) && host.Previous is null, "Host change actors.");
        var done = Next<NpcActionCompletedEvent>(); Check(done.Success && done.Action == new NpcActionId(8), "Action completion.");
        Equal(("ban", (string?)"Griefer"), Next<(string, string?)>());
        Equal(events.Count, i);
        Equal(1, extraHealthCalls);
        failingHealth!.Dispose(); countingHealth!.Dispose();
        Equal(1, server.Scripting.Call<int>("handlerCount", "onPlayerChangeHealth")); // first subscriber still active
    }

    public void Stop()
    {
        foreach (var subscription in subscriptions) subscription.Dispose();
        if (npc.IsValid) npc.Destroy();
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Equal<T>(T expected, T actual)
    {
        bool same = expected is System.Collections.IEnumerable a && actual is System.Collections.IEnumerable b && expected is not string
            ? a.Cast<object?>().SequenceEqual(b.Cast<object?>())
            : EqualityComparer<T>.Default.Equals(expected, actual);
        if (!same) throw new Exception($"Expected {expected}; got {actual}.");
    }
    private static void ThrowsWith<T>(string text, Action action) where T : Exception
    {
        try { action(); } catch (T error) when (error.Message.Contains(text)) { return; }
        throw new Exception($"Expected {typeof(T).Name} containing '{text}'.");
    }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
