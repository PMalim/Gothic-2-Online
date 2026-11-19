using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Zdarzenie, które można anulować wyłącznie podczas jego callbacku (jak w G2O cancelEvent).</summary>
public abstract class CancellableEvent
{
    private readonly CancellableApiEvent source;
    private protected CancellableEvent(CancellableApiEvent source) => this.source = source;
    public void Cancel() => source.Cancel();
}

/// <summary>Postać ma zostać zespawnowana u obserwatora; Cancel ukrywa ją przed nim.</summary>
public sealed class CharacterSpawningForPlayerEvent : CancellableEvent
{
    internal CharacterSpawningForPlayerEvent(PlayerSpawnForPlayerEvent e, Character observer, Character character) : base(e)
    { Observer = observer; Character = character; }
    public Character Observer { get; }
    public Character Character { get; }
}

/// <summary>Próba zmiany świata (ZEN); Cancel ją blokuje.</summary>
public sealed class WorldChangingEvent : CancellableEvent
{
    internal WorldChangingEvent(PlayerChangeWorldEvent e, Character character) : base(e)
    { Character = character; World = e.World; StartPoint = e.Waypoint; }
    public Character Character { get; }
    public WorldName World { get; }
    public WaypointName StartPoint { get; }
}

/// <summary>Podniesienie przedmiotu z ziemi; Cancel je blokuje.</summary>
public sealed class ItemTakenEvent : CancellableEvent
{
    internal ItemTakenEvent(PlayerTakeItemEvent e, Character character) : base(e)
    { Character = character; Item = GroundItemInfo.From(e.ItemGround); }
    public Character Character { get; }
    public GroundItemInfo Item { get; }
}

/// <summary>Wyrzucenie przedmiotu na ziemię; Cancel je blokuje.</summary>
public sealed class ItemDroppedEvent : CancellableEvent
{
    internal ItemDroppedEvent(PlayerDropItemEvent e, Character character) : base(e)
    { Character = character; Item = GroundItemInfo.From(e.ItemGround); }
    public Character Character { get; }
    public GroundItemInfo Item { get; }
}

/// <summary>Dodawanie bana; Cancel go odrzuca. Ban (i jego Meta) jest ważny tylko podczas callbacku.</summary>
public sealed class BanAddingEvent : CancellableEvent
{
    internal BanAddingEvent(BanEvent e) : base(e) => Ban = e.Ban;
    public BanInfo Ban { get; }
}

/// <summary>Usuwanie bana; Cancel je blokuje. Ban (i jego Meta) jest ważny tylko podczas callbacku.</summary>
public sealed class BanRemovingEvent : CancellableEvent
{
    internal BanRemovingEvent(UnbanEvent e) : base(e) => Ban = e.Ban;
    public BanInfo Ban { get; }
}
