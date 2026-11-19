using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Sloty ekwipunku G2O; wartości null oznaczają pusty slot.</summary>
public sealed class Equipment
{
    private readonly Character owner;
    internal Equipment(Character owner) => this.owner = owner;
    private ServerApi Native { get { owner.EnsureUsable(); return owner.Owner.Api.Server; } }
    private EntityId Entity => new(owner.NativeId);
    public ItemInstance? Armor => Native.GetPlayerArmor(Entity);
    public ItemInstance? MeleeWeapon => Native.GetPlayerMeleeWeapon(Entity);
    public ItemInstance? RangedWeapon => Native.GetPlayerRangedWeapon(Entity);
    public ItemInstance? Helmet => Native.GetPlayerHelmet(Entity);
    public ItemInstance? Shield => Native.GetPlayerShield(Entity);
    public ItemInstance? Amulet => Native.GetPlayerAmulet(Entity);
    public ItemInstance? Belt => Native.GetPlayerBelt(Entity);
    public ItemInstance? GetRing(Hand hand) => Native.GetPlayerRing(Entity, hand);
    /// <summary>Runa/zwój w slocie czaru 0–6.</summary>
    public ItemInstance? GetSpell(int slot)
    {
        Validate.Range(slot, 0, 6);
        return Native.GetPlayerSpell(Entity, slot);
    }
}
