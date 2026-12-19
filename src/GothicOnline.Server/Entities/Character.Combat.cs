using GothicOnline.Api;

namespace GothicOnline;

public abstract partial class Character
{
    private Equipment? equipment;

    /// <summary>Equipped armor, weapons, rings, spells and other items.</summary>
    public Equipment Equipment => equipment ??= new Equipment(this);

    public WeaponMode WeaponMode
    {
        get => Owner.Constants.WeaponModes.Decode(Read<int>("getPlayerWeaponMode"));
        set => Write("setPlayerWeaponMode", Owner.Constants.WeaponModes.Encode(value));
    }

    public void DrawWeapon(WeaponMode mode) => Write("drawWeapon", Owner.Constants.WeaponModes.Encode(mode));

    public void RemoveWeapon() => Native.RemoveWeapon(Entity);
    /// <summary>Prepares a spell from slot 0 through 6 with the given mana investment.</summary>
    public void ReadySpell(int slot, int manaInvested)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot); ArgumentOutOfRangeException.ThrowIfNegative(manaInvested);
        Native.ReadySpell(Entity, slot, manaInvested);
    }
    public void UnreadySpell() => Native.UnreadySpell(Entity);
    /// <summary>Applies a hit from this character to the victim using G2O's damage calculation.</summary>
    public bool Hit(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);
        victim.EnsureUsable(Owner);
        return Native.HitPlayer(Entity, victim.Entity);
    }
    /// <summary>Character currently in focus, or null.</summary>
    public Character? Focus => Native.GetPlayerFocus(Entity) is { } id ? Owner.CharacterFromId(id.Value) : null;
}
