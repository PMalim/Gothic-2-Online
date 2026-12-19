using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed record CharacterRespawnedEvent(Character Character);

public sealed record CharacterDiedEvent(Character Victim, Character? Killer);

/// <summary>A G2O damage bit mask that preserves unknown flags.</summary>
public readonly record struct DamageFlags(uint Value);

/// <summary>A damage snapshot that can be retained without keeping Squirrel references alive.</summary>
public readonly record struct DamageInfo(int Amount, DamageFlags Flags, ItemInstance? Weapon, int DistanceCentimeters,
    int? SpellId, int SpellLevel, string? HitNode);

/// <summary>Damage can be adjusted or cancelled during this callback.</summary>
public sealed class CharacterDamagedEvent
{
    private readonly GameEvent scope;
    private readonly GameObject native;
    private DamageInfo description;
    public Character Victim { get; }
    public Character? Attacker { get; }
    public DamageInfo Description => description;
    public int Amount
    {
        get => description.Amount;
        set
        {
            scope.EnsureCurrent();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            native.Set("damage", value);
            description = description with { Amount = value };
        }
    }
    internal CharacterDamagedEvent(GameEvent scope, Character victim, Character? attacker, GameObject native)
    {
        this.scope = scope; this.native = native; Victim = victim; Attacker = attacker;
        string? weapon = native.Get<string?>("item_instance");
        int spell = native.Get<int>("spell_id");
        description = new DamageInfo(native.Get<int>("damage"), new DamageFlags(unchecked((uint)native.Get<int>("flags"))),
            string.IsNullOrEmpty(weapon) ? null : new ItemInstance(weapon), native.Get<int>("distance"),
            spell < 0 ? null : spell, native.Get<int>("spell_level"), native.Get<string?>("node"));
    }
    public void Cancel() => scope.Cancel();
}

public sealed record StatChangedEvent(Character Character, int Previous, int Current);

public sealed record WeaponModeChangedEvent(Character Character, WeaponMode Previous, WeaponMode Current);

public enum EquipmentSlot { Armor, MeleeWeapon, RangedWeapon, Shield, Helmet, HandItem, Amulet, Ring, Belt, Spell }

/// <summary>An equipment change. A null item means removal. Hand applies to rings and hand items. SpellSlot applies to spells.</summary>
public sealed record EquipmentChangedEvent(Character Character, EquipmentSlot Slot, ItemInstance? Item, Hand? Hand = null, int? SpellSlot = null);

public sealed record FaceAnimationToggledEvent(Character Character, AnimationName Animation, bool Playing);

public sealed record FocusChangedEvent(Character Character, Character? Previous, Character? Current);

public sealed record NameColorChangedEvent(Character Character, ColorRgb Color);

public sealed record ChunkChangedEvent(Character Character, ChunkIndex Chunk);

public sealed record WorldEnteredEvent(Character Character, WorldName World);

public sealed record SpellSetupEvent(Character Character, ItemInstance? Spell);

public sealed record SpellCastEvent(Character Character, ItemInstance? Spell, int Level);

/// <summary>Interaction with a Gothic MOB such as a bed, door or chest.</summary>
public sealed record MobInteractionEvent(Character Character, int PreviousState, int CurrentState);

public sealed record ShotEvent(Character Character, ItemInstance? Munition);

public sealed record TeleportedEvent(Character Character, string VobName);

public sealed record CharacterUnspawnedForPlayerEvent(Character Observer, Character Character);
