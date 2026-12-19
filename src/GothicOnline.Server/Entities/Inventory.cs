using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed class Inventory
{
    private readonly Character owner;
    internal Inventory(Character owner) => this.owner = owner;
    /// <summary>Adds a positive quantity of an item instance defined in the server and client game data.</summary>
    public void Give(ItemInstance instance, int amount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        owner.Write("giveItem", instance.Value, amount);
    }
    public void Equip(ItemInstance instance) => owner.Write("equipItem", instance.Value);

    private ServerApi Native { get { owner.EnsureUsable(); return owner.Owner.Api.Server; } }
    private EntityId Entity => new(owner.NativeId);
    /// <summary>Removes a positive quantity of an item.</summary>
    public void Remove(ItemInstance instance, int amount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Native.RemoveItem(Entity, instance, amount);
    }
    /// <summary>Equips an item. For a rune or scroll, the slot selects a position from 0 through 6 on the spell bar.</summary>
    public void Equip(ItemInstance instance, int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        Native.EquipItem(Entity, instance, slot);
    }
    public void Unequip(ItemInstance instance) => Native.UnequipItem(Entity, instance);
    /// <summary>Uses an item as if it were selected in the inventory.</summary>
    public void Use(ItemInstance instance) => Native.UseItem(Entity, instance);
    /// <summary>Uses an item with a specific interaction animation state.</summary>
    public void UseToState(ItemInstance instance, int state) => Native.UseItemToState(Entity, instance, state);
}
