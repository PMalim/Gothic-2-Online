using GothicOnline.Api;

namespace GothicOnline;

public abstract partial class Character
{
    /// <summary>Current health. G2O treats zero health as death.</summary>
    public int Health
    {
        get => Read<int>("getPlayerHealth");
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Write("setPlayerHealth", value); }
    }
    /// <summary>Maximum health, with a minimum of 1.</summary>
    public int MaxHealth
    {
        get => Read<int>("getPlayerMaxHealth");
        set { ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value); Write("setPlayerMaxHealth", value); }
    }
    /// <summary>Nonnegative character strength.</summary>
    public int Strength
    {
        get => Read<int>("getPlayerStrength");
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Write("setPlayerStrength", value); }
    }

    /// <summary>Sets a weapon proficiency from 0 to 100 percent.</summary>
    public void SetWeaponSkill(WeaponSkill skill, Proficiency proficiency) =>
        Write("setPlayerSkillWeapon", Owner.Constants.WeaponSkills.Encode(skill), proficiency.Percent);

    public int Mana
    {
        get => Exists(Native.GetPlayerMana(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMana(Entity, value); }
    }
    public int MaxMana
    {
        get => Exists(Native.GetPlayerMaxMana(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMaxMana(Entity, value); }
    }
    public int Dexterity
    {
        get => Exists(Native.GetPlayerDexterity(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerDexterity(Entity, value); }
    }
    /// <summary>Magic circle from 0 to 6 in Gothic II.</summary>
    public int MagicLevel
    {
        get => Exists(Native.GetPlayerMagicLevel(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMagicLevel(Entity, value); }
    }
    public Proficiency GetWeaponSkill(WeaponSkill skill) => new(Exists(Native.GetPlayerSkillWeapon(Entity, skill)));
    /// <summary>Protection against a damage type, based on the character instance and equipped items.</summary>
    public int GetProtection(DamageType damageType) => Exists(Native.GetPlayerProtection(Entity, damageType));
    public int GetTalent(Talent talent) => Exists(Native.GetPlayerTalent(Entity, talent));
    public void SetTalent(Talent talent, int value) => Native.SetPlayerTalent(Entity, talent, value);
    /// <summary>A G2O context value used by client scripts, such as damage or equipment context.</summary>
    public int GetContext(PlayerContext context) => Exists(Native.GetPlayerContext(Entity, context));
    public void SetContext(PlayerContext context, int value) => Native.SetPlayerContext(Entity, context, value);
}
