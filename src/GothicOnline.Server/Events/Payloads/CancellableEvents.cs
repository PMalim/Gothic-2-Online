using GothicOnline.Api;

namespace GothicOnline;

/// <summary>An event that can be cancelled during its callback.</summary>
public abstract class CancellableEvent
{
    private readonly CancellableApiEvent source;
    private protected CancellableEvent(CancellableApiEvent source) => this.source = source;
    public void Cancel() => source.Cancel();
}

/// <summary>A character is about to spawn for an observer. Cancelling hides it from that observer.</summary>
public sealed class CharacterSpawningForPlayerEvent : CancellableEvent
{
    internal CharacterSpawningForPlayerEvent(PlayerSpawnForPlayerEvent e, Character observer, Character character) : base(e)
    { Observer = observer; Character = character; }
    public Character Observer { get; }
    public Character Character { get; }
}

/// <summary>An attempted world change. Cancelling prevents the change.</summary>
public sealed class WorldChangingEvent : CancellableEvent
{
    internal WorldChangingEvent(PlayerChangeWorldEvent e, Character character) : base(e)
    { Character = character; World = e.World; StartPoint = e.Waypoint; }
    public Character Character { get; }
    public WorldName World { get; }
    public WaypointName StartPoint { get; }
}

/// <summary>An attempt to pick up a ground item. Cancelling prevents the pickup.</summary>
public sealed class ItemTakenEvent : CancellableEvent
{
    internal ItemTakenEvent(PlayerTakeItemEvent e, Character character) : base(e)
    { Character = character; Item = GroundItemInfo.From(e.ItemGround); }
    public Character Character { get; }
    public GroundItemInfo Item { get; }
}

/// <summary>An attempt to drop an item. Cancelling prevents the drop.</summary>
public sealed class ItemDroppedEvent : CancellableEvent
{
    internal ItemDroppedEvent(PlayerDropItemEvent e, Character character) : base(e)
    { Character = character; Item = GroundItemInfo.From(e.ItemGround); }
    public Character Character { get; }
    public GroundItemInfo Item { get; }
}

/// <summary>A pending ban. Cancelling rejects it. The ban and its metadata are valid only during the callback.</summary>
public sealed class BanAddingEvent : CancellableEvent
{
    internal BanAddingEvent(BanEvent e) : base(e) => Ban = e.Ban;
    public BanInfo Ban { get; }
}

/// <summary>A pending ban removal. Cancelling prevents it. The ban and its metadata are valid only during the callback.</summary>
public sealed class BanRemovingEvent : CancellableEvent
{
    internal BanRemovingEvent(UnbanEvent e) : base(e) => Ban = e.Ban;
    public BanInfo Ban { get; }
}
