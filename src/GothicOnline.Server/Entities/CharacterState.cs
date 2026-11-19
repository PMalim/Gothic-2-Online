using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Migawka stanu postaci z <see cref="Server.Snapshot"/>. Wartości są kopiami; Character nadal sprawdza swój cykl życia.</summary>
public readonly record struct CharacterState(Character Character, bool Exists, bool IsSpawned, bool IsDead, int Health, int MaxHealth,
    Position Position, WorldName? World, VirtualWorldId VirtualWorld);

/// <summary>Migawka stanu NPC z <see cref="NpcCollection.Snapshot"/>. Host null = NPC nie jest symulowany przez żadnego gracza.</summary>
public readonly record struct NpcState(Npc Npc, bool Exists, bool IsDead, Player? Host, Position Position, int PendingActions,
    WeaponMode WeaponMode, int Health, int MaxHealth);
