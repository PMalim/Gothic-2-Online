using GothicOnline.Api;

namespace GothicOnline;

/// <summary>A character snapshot returned by <see cref="Server.Snapshot"/>. Its values are copies and the character wrapper still tracks its own lifetime.</summary>
public readonly record struct CharacterState(Character Character, bool Exists, bool IsSpawned, bool IsDead, int Health, int MaxHealth,
    Position Position, WorldName? World, VirtualWorldId VirtualWorld);

/// <summary>An NPC snapshot returned by <see cref="NpcCollection.Snapshot"/>. A null host means no player is simulating the NPC.</summary>
public readonly record struct NpcState(Npc Npc, bool Exists, bool IsDead, Player? Host, Position Position, int PendingActions,
    WeaponMode WeaponMode, int Health, int MaxHealth);
