using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed record CharacterRespawnedEvent(Character Character);

public sealed record CharacterDiedEvent(Character Victim, Character? Killer);

/// <summary>Maska obrażeń G2O. Zachowuje także bity nieznane tej wersji SDK.</summary>
public readonly record struct DamageFlags(uint Value);

/// <summary>Migawka danych obrażeń; jej przechowywanie nie utrzymuje referencji Squirrel.</summary>
public readonly record struct DamageInfo(int Amount, DamageFlags Flags, ItemInstance? Weapon, int DistanceCentimeters,
    int? SpellId, int SpellLevel, string? HitNode);

/// <summary>Obrażenia można zmieniać lub anulować wyłącznie podczas tego callbacku.</summary>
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

/// <summary>Zmiana ekwipunku. Item null oznacza zdjęcie przedmiotu. Hand dotyczy Ring/HandItem, SpellSlot dotyczy Spell.</summary>
public sealed record EquipmentChangedEvent(Character Character, EquipmentSlot Slot, ItemInstance? Item, Hand? Hand = null, int? SpellSlot = null);

public sealed record FaceAnimationToggledEvent(Character Character, AnimationName Animation, bool Playing);

public sealed record FocusChangedEvent(Character Character, Character? Previous, Character? Current);

public sealed record NameColorChangedEvent(Character Character, ColorRgb Color);

public sealed record ChunkChangedEvent(Character Character, ChunkIndex Chunk);

public sealed record WorldEnteredEvent(Character Character, WorldName World);

public sealed record SpellSetupEvent(Character Character, ItemInstance? Spell);

public sealed record SpellCastEvent(Character Character, ItemInstance? Spell, int Level);

/// <summary>Interakcja z obiektem MOB (łóżko, drzwi, skrzynia); stany zgodne z Gothic.</summary>
public sealed record MobInteractionEvent(Character Character, int PreviousState, int CurrentState);

public sealed record ShotEvent(Character Character, ItemInstance? Munition);

public sealed record TeleportedEvent(Character Character, string VobName);

public sealed record CharacterUnspawnedForPlayerEvent(Character Observer, Character Character);
