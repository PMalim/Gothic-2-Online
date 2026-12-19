using GothicOnline.Api;

namespace GothicOnline;

/// <summary>A handle to an item on the ground. Each operation checks whether it is still there.</summary>
public sealed class GroundItem
{
    private readonly Server server;
    private bool destroyed;
    public GroundItemId Id { get; }
    internal GroundItem(Server server, GroundItemId id) { this.server = server; Id = id; }
    private T With<T>(Func<ItemGround, T> read)
    {
        server.CheckThread();
        ObjectDisposedException.ThrowIf(destroyed, this);
        using ItemGround item = server.Api.ItemsGround.GetById(Id) ?? throw new GothicApiException($"Ground item {Id.Value} no longer exists.");
        return read(item);
    }
    private void With(Action<ItemGround> write) => With<bool>(item => { write(item); return true; });
    /// <summary>Whether the item is still on the ground.</summary>
    public bool Exists
    {
        get
        {
            server.CheckThread();
            if (destroyed) return false;
            using ItemGround? item = server.Api.ItemsGround.GetById(Id);
            return item is not null;
        }
    }
    public GroundItemInfo Snapshot() => With(GroundItemInfo.From);
    public ItemInstance Instance => With(item => item.Instance);
    public int Amount => With(item => item.Amount);
    public WorldName World => With(item => item.World);
    public bool PhysicsEnabled { get => With(item => item.PhysicsEnabled); set => With(item => item.PhysicsEnabled = value); }
    public VirtualWorldId VirtualWorld { get => With(item => item.VirtualWorld); set => With(item => item.VirtualWorld = value); }
    public Position Position
    {
        get => With(item => Character.ToPosition(item.GetPositionValue()));
        set => With(item => item.SetPosition(value.X, value.Y, value.Z));
    }
    public EulerAngles Rotation
    {
        get => With(item => { Vec3Value rotation = item.GetRotationValue(); return new EulerAngles(rotation.X, rotation.Y, rotation.Z); });
        set
        {
            Validate.Finite(value.X); Validate.Finite(value.Y); Validate.Finite(value.Z);
            With(item => item.SetRotation(value.X, value.Y, value.Z));
        }
    }
    /// <summary>Removes the item from the world. The handle is disposed after removal.</summary>
    public void Destroy()
    {
        server.CheckThread();
        ObjectDisposedException.ThrowIf(destroyed, this);
        server.Api.ItemsGround.Destroy(Id);
        destroyed = true;
    }
    public override string ToString() => $"GroundItem({Id.Value})";
}

/// <summary>A snapshot of an item on the ground.</summary>
public sealed record GroundItemInfo(GroundItemId Id, ItemInstance Instance, int Amount, Position Position, EulerAngles Rotation,
    WorldName World, VirtualWorldId VirtualWorld, bool PhysicsEnabled)
{
    internal static GroundItemInfo From(ItemGround item)
    {
        Vec3Value rotation = item.GetRotationValue();
        return new(item.Id, item.Instance, item.Amount, Character.ToPosition(item.GetPositionValue()), new EulerAngles(rotation.X, rotation.Y, rotation.Z),
            item.World, item.VirtualWorld, item.PhysicsEnabled);
    }
}
