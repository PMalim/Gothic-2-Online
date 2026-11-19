using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Typowane zdarzenia serwera G2O 0.3.9. Subskrypcje wykonują się synchronicznie na wątku gry.</summary>
public sealed class ServerEvents
{
    public ServerEvent Initialized { get; }
    public ServerEvent Exiting { get; }
    public ServerEvent<TickEvent> Tick { get; }
    public ServerEvent<PlayerJoinedEvent> PlayerJoined { get; }
    public ServerEvent<PlayerDisconnectedEvent> PlayerDisconnected { get; }
    public ServerEvent<PlayerCommandEvent> PlayerCommand { get; }
    public ServerEvent<PlayerMessageEvent> PlayerMessage { get; }
    public ServerEvent<CharacterRespawnedEvent> CharacterRespawned { get; }
    public ServerEvent<CharacterDamagedEvent> CharacterDamaged { get; }
    public ServerEvent<NpcCreatedEvent> NpcCreated { get; }
    public ServerEvent<NpcDestroyedEvent> NpcDestroyed { get; }
    internal ServerEvents(Server server)
    {
        Initialized = new(server, "onInit");
        Exiting = new(server, "onExit");
        Tick = new(server, "onTick", e => { e.RequireCount(0); return new TickEvent(server.Clock.Elapsed, server.Clock.Delta); }, hasCharacter: false);
        PlayerJoined = new(server, "onPlayerJoin", e => { e.RequireCount(1); return new(server.Players.Attach(e.Get<int>(0))); });
        PlayerDisconnected = new(server, "onPlayerDisconnect", e =>
        {
            e.RequireCount(2);
            int code = e.Get<int>(1);
            DisconnectReason reason;
            try { reason = server.Constants.DisconnectReasons.Decode(code); }
            catch (GothicApiContractException) { reason = DisconnectReason.Unknown; }
            return new(server.Players.Disconnecting(e.Get<int>(0)), reason, code);
        });
        PlayerCommand = new(server, "onPlayerCommand", e =>
        { e.RequireCount(3); return new(server.Players.Attach(e.Get<int>(0)), e.Get<string>(1), e.Get<string>(2)); });
        PlayerMessage = new(server, "onPlayerMessage", e =>
        { e.RequireCount(2); return new(server.Players.Attach(e.Get<int>(0)), e.Get<string>(1)); });
        CharacterRespawned = new(server, "onPlayerRespawn", e =>
        { e.RequireCount(1); return new(server.CharacterFromId(e.Get<int>(0))); });
        NpcCreated = new(server, "onNpcCreated", e => { e.RequireCount(1); return new(server.Npcs.Attach(e.Get<int>(0))); });
        NpcDestroyed = new(server, "onNpcDestroyed", e => { e.RequireCount(1); return new(server.Npcs.Destroying(e.Get<int>(0))); });
        CharacterDamaged = new(server, "onPlayerDamage", e =>
        {
            e.RequireCount(3);
            int attacker = e.Get<int>(1);
            if (attacker < -1) throw new GothicApiContractException("Invalid damage source id.");
            return new(e, server.CharacterFromId(e.Get<int>(0)), attacker == -1 ? null : server.CharacterFromId(attacker), e.Get<GameObject>(2));
        });
        InitializeFullEvents(server);
    }

    public ServerEvent<CharacterDiedEvent> CharacterDied { get; private set; } = null!;
    public ServerEvent<StatChangedEvent> HealthChanged { get; private set; } = null!;
    public ServerEvent<StatChangedEvent> MaxHealthChanged { get; private set; } = null!;
    public ServerEvent<StatChangedEvent> ManaChanged { get; private set; } = null!;
    public ServerEvent<StatChangedEvent> MaxManaChanged { get; private set; } = null!;
    public ServerEvent<WeaponModeChangedEvent> WeaponModeChanged { get; private set; } = null!;
    /// <summary>Wszystkie zmiany ekwipunku (10 natywnych zdarzeń onPlayerEquip*).</summary>
    public ServerEvent<EquipmentChangedEvent> EquipmentChanged { get; private set; } = null!;
    public ServerEvent<FaceAnimationToggledEvent> FaceAnimationToggled { get; private set; } = null!;
    public ServerEvent<FocusChangedEvent> FocusChanged { get; private set; } = null!;
    public ServerEvent<NameColorChangedEvent> NameColorChanged { get; private set; } = null!;
    public ServerEvent<ChunkChangedEvent> ChunkChanged { get; private set; } = null!;
    public ServerEvent<WorldEnteredEvent> WorldEntered { get; private set; } = null!;
    public ServerEvent<WorldChangingEvent> WorldChanging { get; private set; } = null!;
    public ServerEvent<ItemTakenEvent> ItemTaken { get; private set; } = null!;
    public ServerEvent<ItemDroppedEvent> ItemDropped { get; private set; } = null!;
    public ServerEvent<SpellSetupEvent> SpellSetup { get; private set; } = null!;
    public ServerEvent<SpellCastEvent> SpellCast { get; private set; } = null!;
    public ServerEvent<MobInteractionEvent> MobInteraction { get; private set; } = null!;
    public ServerEvent<ShotEvent> Shot { get; private set; } = null!;
    public ServerEvent<TeleportedEvent> Teleported { get; private set; } = null!;
    public ServerEvent<CheatDetectedEvent> CheatDetected { get; private set; } = null!;
    public ServerEvent<CharacterSpawningForPlayerEvent> CharacterSpawningForPlayer { get; private set; } = null!;
    public ServerEvent<CharacterUnspawnedForPlayerEvent> CharacterUnspawnedForPlayer { get; private set; } = null!;
    public ServerEvent<PacketReceivedEvent> PacketReceived { get; private set; } = null!;
    public ServerEvent<BanAddingEvent> BanAdding { get; private set; } = null!;
    public ServerEvent<BanRemovingEvent> BanRemoving { get; private set; } = null!;
    public ServerEvent<GameTimeChangedEvent> GameTimeChanged { get; private set; } = null!;
    public ServerEvent<NpcHostChangedEvent> NpcHostChanged { get; private set; } = null!;
    public ServerEvent<NpcActionDispatchedEvent> NpcActionDispatched { get; private set; } = null!;
    /// <summary>
    /// Host zgłosił wynik akcji NPC (<c>onNpcActionFinished</c>). G2O przetwarza wtedy kolejkę akcji tego NPC: w handlerze
    /// nie dodawaj, nie czyść akcji ani nie niszcz NPC (serwer pada) — odłóż reakcję przez <see cref="Server.Post"/>.
    /// </summary>
    public ServerEvent<NpcActionCompletedEvent> NpcActionCompleted { get; private set; } = null!;

    private void InitializeFullEvents(Server server)
    {
        ApiEvents api = server.Api.Events;
        Character C(EntityId id) => server.CharacterFromId(id.Value);
        Character? Optional(EntityId? id) => id is { } value ? C(value) : null;
        Player P(PlayerId id) => server.Players.Attach(id.Value);
        Player? OptionalPlayer(PlayerId? id) => id is { } value ? P(value) : null;
        Npc N(NpcId id) => server.Npcs.Attach(id.Value);
        static ServerEvent<T> On<T, TSource>(Func<Action<TSource>, int, EventFilter?, IDisposable> native, Func<TSource, T> map, bool hasCharacter = true) =>
            new((callback, priority, filter) => native(e => callback(map(e)), priority, filter), hasCharacter);

        CharacterDied = On<CharacterDiedEvent, PlayerDeadEvent>(api.OnPlayerDead, e => new(C(e.Playerid), Optional(e.Killerid)));
        HealthChanged = On<StatChangedEvent, PlayerChangeHealthEvent>(api.OnPlayerChangeHealth, e => new(C(e.Playerid), e.OldHP, e.NewHP));
        MaxHealthChanged = On<StatChangedEvent, PlayerChangeMaxHealthEvent>(api.OnPlayerChangeMaxHealth, e => new(C(e.Playerid), e.OldMaxHP, e.NewMaxHP));
        ManaChanged = On<StatChangedEvent, PlayerChangeManaEvent>(api.OnPlayerChangeMana, e => new(C(e.Playerid), e.Previous, e.Current));
        MaxManaChanged = On<StatChangedEvent, PlayerChangeMaxManaEvent>(api.OnPlayerChangeMaxMana, e => new(C(e.Playerid), e.Previous, e.Current));
        WeaponModeChanged = On<WeaponModeChangedEvent, PlayerChangeWeaponModeEvent>(api.OnPlayerChangeWeaponMode,
            e => new(C(e.Playerid), e.OldWeaponMode, e.NewWeaponMode));
        FaceAnimationToggled = On<FaceAnimationToggledEvent, PlayerToggleFaceAniEvent>(api.OnPlayerToggleFaceAni, e => new(C(e.Playerid), e.AniName, e.Toggle));
        FocusChanged = On<FocusChangedEvent, PlayerChangeFocusEvent>(api.OnPlayerChangeFocus,
            e => new(C(e.Playerid), Optional(e.OldFocusId), Optional(e.NewFocusId)));
        NameColorChanged = On<NameColorChangedEvent, PlayerChangeColorEvent>(api.OnPlayerChangeColor,
            e => new(C(e.Playerid), ColorRgb.FromRgb(e.R, e.G, e.B)));
        // The Vec2i argument is read inside the native module (event argument shape): no handle, no extra round trips.
        ChunkChanged = new(server, "onPlayerChangeChunk", e =>
        {
            e.RequireCount(2);
            if (e.Arguments[1] is not object?[] { Length: 2 } chunk) throw new GothicApiContractException("onPlayerChangeChunk expected a Vec2i.");
            return new(server.CharacterFromId(e.Get<int>(0)), new ChunkIndex(BridgeValues.Convert<int>(chunk[0]), BridgeValues.Convert<int>(chunk[1])));
        }, ApiEventShapes.OnPlayerChangeChunk);
        WorldEntered = On<WorldEnteredEvent, PlayerEnterWorldEvent>(api.OnPlayerEnterWorld, e => new(C(e.Playerid), e.World));
        WorldChanging = On<WorldChangingEvent, PlayerChangeWorldEvent>(api.OnPlayerChangeWorld, e => new(e, C(e.Playerid)));
        ItemTaken = On<ItemTakenEvent, PlayerTakeItemEvent>(api.OnPlayerTakeItem, e => new(e, C(e.Playerid)));
        ItemDropped = On<ItemDroppedEvent, PlayerDropItemEvent>(api.OnPlayerDropItem, e => new(e, C(e.Playerid)));
        SpellSetup = On<SpellSetupEvent, PlayerSpellSetupEvent>(api.OnPlayerSpellSetup, e => new(C(e.Playerid), e.Instance));
        SpellCast = On<SpellCastEvent, PlayerSpellCastEvent>(api.OnPlayerSpellCast, e => new(C(e.Playerid), e.Instance, e.SpellLevel));
        MobInteraction = On<MobInteractionEvent, PlayerMobInteractEvent>(api.OnPlayerMobInteract, e => new(C(e.Playerid), e.From, e.To));
        Shot = On<ShotEvent, PlayerShotEvent>(api.OnPlayerShot, e => new(C(e.Playerid), e.Munition));
        Teleported = On<TeleportedEvent, PlayerTeleportEvent>(api.OnPlayerTeleport, e => new(C(e.Playerid), e.VobName));
        CheatDetected = On<CheatDetectedEvent, PlayerUseCheatEvent>(api.OnPlayerUseCheat,
            e => new(P(new PlayerId(e.Playerid.Value)), e.Type == server.Api.Constants.AC_SPEED_HACK ? CheatType.SpeedHack : CheatType.Unknown, e.Type));
        CharacterSpawningForPlayer = On<CharacterSpawningForPlayerEvent, PlayerSpawnForPlayerEvent>(api.OnPlayerSpawnForPlayer,
            e => new(e, C(e.Playerid), C(e.Spawnid)));
        CharacterUnspawnedForPlayer = On<CharacterUnspawnedForPlayerEvent, PlayerUnspawnForPlayerEvent>(api.OnPlayerUnspawnForPlayer,
            e => new(C(e.Playerid), C(e.Spawnid)));
        PacketReceived = On<PacketReceivedEvent, PacketEvent>(api.OnPacket, e => new(P(e.Playerid), e.Packet));
        BanAdding = On<BanAddingEvent, BanEvent>(api.OnBan, e => new(e), hasCharacter: false);
        BanRemoving = On<BanRemovingEvent, UnbanEvent>(api.OnUnban, e => new(e), hasCharacter: false);
        GameTimeChanged = On<GameTimeChangedEvent, TimeEvent>(api.OnTime, e => new(e.Day, new GameTime(e.Hour, e.Min)), hasCharacter: false);
        NpcHostChanged = On<NpcHostChangedEvent, NpcChangeHostPlayerEvent>(api.OnNpcChangeHostPlayer,
            e => new(N(e.NpcId), OptionalPlayer(e.CurrentId), OptionalPlayer(e.PreviousId)));
        NpcActionDispatched = On<NpcActionDispatchedEvent, NpcActionSentEvent>(api.OnNpcActionSent, e => new(N(e.NpcId), e.ActionType, e.ActionId));
        NpcActionCompleted = On<NpcActionCompletedEvent, NpcActionFinishedEvent>(api.OnNpcActionFinished,
            e => new(N(e.NpcId), e.ActionType, e.ActionId, e.Result));

        EquipmentChanged = new((callback, priority, filter) => CompositeSubscription.Create(
            () => api.OnPlayerEquipArmor(e => callback(new(C(e.Playerid), EquipmentSlot.Armor, e.Instance)), priority, filter),
            () => api.OnPlayerEquipMeleeWeapon(e => callback(new(C(e.Playerid), EquipmentSlot.MeleeWeapon, e.Instance)), priority, filter),
            () => api.OnPlayerEquipRangedWeapon(e => callback(new(C(e.Playerid), EquipmentSlot.RangedWeapon, e.Instance)), priority, filter),
            () => api.OnPlayerEquipShield(e => callback(new(C(e.Playerid), EquipmentSlot.Shield, e.Instance)), priority, filter),
            () => api.OnPlayerEquipHelmet(e => callback(new(C(e.Playerid), EquipmentSlot.Helmet, e.Instance)), priority, filter),
            () => api.OnPlayerEquipHandItem(e => callback(new(C(e.Playerid), EquipmentSlot.HandItem, e.Instance, e.Hand)), priority, filter),
            () => api.OnPlayerEquipAmulet(e => callback(new(C(e.Playerid), EquipmentSlot.Amulet, e.Instance)), priority, filter),
            () => api.OnPlayerEquipRing(e => callback(new(C(e.Playerid), EquipmentSlot.Ring, e.Instance, e.HandId)), priority, filter),
            () => api.OnPlayerEquipBelt(e => callback(new(C(e.Playerid), EquipmentSlot.Belt, e.Instance)), priority, filter),
            () => api.OnPlayerEquipSpell(e => callback(new(C(e.Playerid), EquipmentSlot.Spell, e.Instance, SpellSlot: e.SlotId)), priority, filter)));
    }
}
