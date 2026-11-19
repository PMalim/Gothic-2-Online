using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Przedmioty na ziemi (ItemsGround). Obiekty GroundItem są uchwytami po id, bez referencji Squirrel.</summary>
public sealed class GroundItemCollection
{
    private readonly Server server;
    internal GroundItemCollection(Server server) => this.server = server;
    /// <summary>Tworzy przedmiot na ziemi w danym świecie.</summary>
    public GroundItem Create(ItemInstance instance, Position position, WorldName world, int amount = 1,
        VirtualWorldId virtualWorld = default, bool physicsEnabled = false, EulerAngles rotation = default)
    {
        server.CheckThread();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Validate.Finite(rotation.X); Validate.Finite(rotation.Y); Validate.Finite(rotation.Z);
        GroundItemId id = server.Api.ItemsGround.Create(new GroundItemOptions(instance, amount, physicsEnabled, position, rotation, world, virtualWorld));
        return new GroundItem(server, id);
    }
    /// <summary>Przedmiot o danym id albo null, gdy już nie istnieje.</summary>
    public GroundItem? Find(GroundItemId id)
    {
        server.CheckThread();
        using ItemGround? item = server.Api.ItemsGround.GetById(id);
        return item is null ? null : new GroundItem(server, id);
    }
}
