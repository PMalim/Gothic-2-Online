using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed class Inventory
{
    private readonly Character owner;
    internal Inventory(Character owner) => this.owner = owner;
    /// <summary>Dodaje dodatnią liczbę przedmiotów. Instancja musi istnieć w danych gry serwera i klienta.</summary>
    public void Give(ItemInstance instance, int amount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        owner.Write("giveItem", instance.Value, amount);
    }
    public void Equip(ItemInstance instance) => owner.Write("equipItem", instance.Value);

    private ServerApi Native { get { owner.EnsureUsable(); return owner.Owner.Api.Server; } }
    private EntityId Entity => new(owner.NativeId);
    /// <summary>Usuwa dodatnią liczbę przedmiotów.</summary>
    public void Remove(ItemInstance instance, int amount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Native.RemoveItem(Entity, instance, amount);
    }
    /// <summary>Zakłada przedmiot; dla run/zwojów slot wskazuje miejsce w pasku czarów (0–6).</summary>
    public void Equip(ItemInstance instance, int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        Native.EquipItem(Entity, instance, slot);
    }
    public void Unequip(ItemInstance instance) => Native.UnequipItem(Entity, instance);
    /// <summary>Używa przedmiotu (np. mikstury) tak jak z ekwipunku.</summary>
    public void Use(ItemInstance instance) => Native.UseItem(Entity, instance);
    /// <summary>Używa przedmiotu do konkretnego stanu animacji interakcji.</summary>
    public void UseToState(ItemInstance instance, int state) => Native.UseItemToState(Entity, instance, state);
}
