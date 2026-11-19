using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public readonly record struct TickEvent(TimeSpan Elapsed, TimeSpan Delta);

public sealed record PlayerJoinedEvent(Player Player);

public sealed record PlayerDisconnectedEvent(Player Player, DisconnectReason Reason, int NativeReasonCode);

public sealed record PlayerCommandEvent(Player Player, string Command, string Parameters);

public sealed record PlayerMessageEvent(Player Player, string Message);

/// <summary>Pakiet od klienta. Packet jest ważny tylko w trakcie callbacku; odczytaj dane od razu.</summary>
public sealed record PacketReceivedEvent(Player Player, Packet Packet);

public enum CheatType { SpeedHack, Unknown }

public sealed record CheatDetectedEvent(Player Player, CheatType Type, int NativeType);

public sealed record GameTimeChangedEvent(int Day, GameTime Time);
