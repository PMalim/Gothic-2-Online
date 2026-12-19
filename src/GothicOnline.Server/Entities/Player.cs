using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>A connected player. G2O can reuse the ID after disconnection.</summary>
public sealed class Player : Character
{
    public PlayerId Id { get; }
    internal Player(Server owner, PlayerId id) : base(owner, id.Value) => Id = id;
    public bool IsConnected => IsValid && Read<bool>("isPlayerConnected");
    public void SendMessage(ColorRgb color, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Write("sendMessageToPlayer", color.R, color.G, color.B, message);
    }

    /// <summary>Network latency in milliseconds.</summary>
    public TimeSpan Ping => TimeSpan.FromMilliseconds(Exists(Native.GetPlayerPing(Id)));
    public string IpAddress => Native.GetPlayerIP(Id);
    public string MacAddress => Native.GetPlayerMacAddr(Id);
    public string Serial => Native.GetPlayerSerial(Id);
    /// <summary>Unique client hardware identifier.</summary>
    public string Uid => Native.GetPlayerUID(Id);
    /// <summary>Disconnects the player. The wrapper becomes invalid after the disconnect event.</summary>
    public void Kick(string reason = "")
    {
        ArgumentNullException.ThrowIfNull(reason);
        Native.Kick(Id, reason);
    }
    /// <summary>Bans the player for a whole number of minutes, with a minimum of one. Use null for a permanent ban.</summary>
    public void Ban(TimeSpan? duration, string reason = "")
    {
        ArgumentNullException.ThrowIfNull(reason);
        int minutes = 0;
        if (duration is { } value)
        {
            if (value.Ticks % TimeSpan.TicksPerMinute != 0 || value.TotalMinutes < 1 || value.TotalMinutes > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(duration), "Expected whole minutes, at least 1; use null for a permanent ban.");
            minutes = (int)value.TotalMinutes;
        }
        Native.Ban(Id, minutes, reason);
    }
    /// <summary>Sends a chat message to this player under the sender's name.</summary>
    public void SendPlayerMessage(Player sender, ColorRgb color, string message)
    {
        ArgumentNullException.ThrowIfNull(sender); ArgumentNullException.ThrowIfNull(message);
        sender.EnsureUsable(Owner);
        Native.SendPlayerMessageToPlayer(sender.Id, Id, color.R, color.G, color.B, message);
    }
    /// <summary>Sends a packet to this player's client, where it raises <c>onPacket</c>.</summary>
    public void Send(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        EnsureUsable();
        packet.Send(Id, reliability);
    }
    /// <summary>Sends a packet to players who can see this player through streaming.</summary>
    public void SendToStreamed(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        EnsureUsable();
        packet.SendStreamed(Id, reliability);
    }
}
