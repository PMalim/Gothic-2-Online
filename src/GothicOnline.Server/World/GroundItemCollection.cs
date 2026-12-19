using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Ground items managed by G2O. The SDK uses item IDs to address them.</summary>
public sealed class GroundItemCollection
{
    private readonly Server server;
    internal GroundItemCollection(Server server) => this.server = server;
    /// <summary>Creates an item on the ground in the given world.</summary>
    public GroundItem Create(ItemInstance instance, Position position, WorldName world, int amount = 1,
        VirtualWorldId virtualWorld = default, bool physicsEnabled = false, EulerAngles rotation = default)
    {
        server.CheckThread();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Validate.Finite(rotation.X); Validate.Finite(rotation.Y); Validate.Finite(rotation.Z);
        GroundItemId id = server.Api.ItemsGround.Create(new GroundItemOptions(instance, amount, physicsEnabled, position, rotation, world, virtualWorld));
        return new GroundItem(server, id);
    }
    /// <summary>Finds an item by ID, or returns null if the item is gone.</summary>
    public GroundItem? Find(GroundItemId id)
    {
        server.CheckThread();
        using ItemGround? item = server.Api.ItemsGround.GetById(id);
        return item is null ? null : new GroundItem(server, id);
    }
}
