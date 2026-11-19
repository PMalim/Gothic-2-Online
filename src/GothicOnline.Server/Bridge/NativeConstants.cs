namespace GothicOnline;

internal sealed class NativeConstants(Server server)
{
    internal EnumBinding<WeaponMode> WeaponModes { get; } = new(server,
        (WeaponMode.None, "WEAPONMODE_NONE"), (WeaponMode.Fists, "WEAPONMODE_FIST"), (WeaponMode.Dagger, "WEAPONMODE_DAG"),
        (WeaponMode.OneHandedSword, "WEAPONMODE_1HS"), (WeaponMode.TwoHandedSword, "WEAPONMODE_2HS"),
        (WeaponMode.Bow, "WEAPONMODE_BOW"), (WeaponMode.Crossbow, "WEAPONMODE_CBOW"), (WeaponMode.Magic, "WEAPONMODE_MAG"), (WeaponMode.Maximum, "WEAPONMODE_MAX"));
    internal EnumBinding<WeaponSkill> WeaponSkills { get; } = new(server,
        (WeaponSkill.OneHanded, "WEAPON_1H"), (WeaponSkill.TwoHanded, "WEAPON_2H"),
        (WeaponSkill.Bow, "WEAPON_BOW"), (WeaponSkill.Crossbow, "WEAPON_CBOW"));
    internal EnumBinding<MeleeAttack> MeleeAttacks { get; } = new(server,
        (MeleeAttack.Forward, "ATTACK_FORWARD"), (MeleeAttack.Left, "ATTACK_LEFT"), (MeleeAttack.Right, "ATTACK_RIGHT"), (MeleeAttack.Run, "ATTACK_RUN"));
    internal EnumBinding<DisconnectReason> DisconnectReasons { get; } = new(server,
        (DisconnectReason.Disconnected, "DISCONNECTED"), (DisconnectReason.LostConnection, "LOST_CONNECTION"), (DisconnectReason.Crashed, "HAS_CRASHED"));
}

internal sealed class EnumBinding<T>(Server server, params (T Value, string Name)[] definitions) where T : struct, Enum
{
    private readonly Dictionary<T, int> encoded = [];
    internal int Encode(T value)
    {
        server.CheckThread();
        if (encoded.TryGetValue(value, out int native)) return native;
        foreach (var definition in definitions)
            if (EqualityComparer<T>.Default.Equals(definition.Value, value))
            {
                native = server.Constant<int>(definition.Name);
                encoded.Add(value, native);
                return native;
            }
        throw new ArgumentOutOfRangeException(nameof(value), value, $"Unknown {typeof(T).Name}.");
    }
    internal T Decode(int value)
    {
        foreach (var definition in definitions) if (Encode(definition.Value) == value) return definition.Value;
        throw new GothicApiContractException($"G2O returned unknown {typeof(T).Name} code {value}.");
    }
}
