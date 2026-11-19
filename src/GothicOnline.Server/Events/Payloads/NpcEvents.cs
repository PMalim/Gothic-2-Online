using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed record NpcCreatedEvent(Npc Npc);

public sealed record NpcDestroyedEvent(Npc Npc);

public sealed record NpcHostChangedEvent(Npc Npc, Player? Current, Player? Previous);

public sealed record NpcActionDispatchedEvent(Npc Npc, NpcActionType Type, NpcActionId Action);

public sealed record NpcActionCompletedEvent(Npc Npc, NpcActionType Type, NpcActionId Action, bool Success);
