using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public readonly record struct TickEvent(TimeSpan Elapsed, TimeSpan Delta);

public sealed record PlayerJoinedEvent(Player Player);

public sealed record PlayerDisconnectedEvent(Player Player, DisconnectReason Reason, int NativeReasonCode);

public sealed record PlayerCommandEvent(Player Player, string Command, string Parameters);

public sealed record PlayerMessageEvent(Player Player, string Message);

/// <summary>A packet from a client. Read it during the event callback.</summary>
public sealed record PacketReceivedEvent(Player Player, Packet Packet);

public enum CheatType { SpeedHack, Unknown }

public sealed record CheatDetectedEvent(Player Player, CheatType Type, int NativeType);

public sealed record GameTimeChangedEvent(int Day, GameTime Time);
