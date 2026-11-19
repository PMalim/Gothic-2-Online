using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Połączenie rzeczywistego gracza. Id może zostać ponownie użyte po jego rozłączeniu.</summary>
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

    /// <summary>Ping w milisekundach.</summary>
    public TimeSpan Ping => TimeSpan.FromMilliseconds(Exists(Native.GetPlayerPing(Id)));
    public string IpAddress => Native.GetPlayerIP(Id);
    public string MacAddress => Native.GetPlayerMacAddr(Id);
    public string Serial => Native.GetPlayerSerial(Id);
    /// <summary>Unikalny identyfikator sprzętu klienta.</summary>
    public string Uid => Native.GetPlayerUID(Id);
    /// <summary>Rozłącza gracza. Obiekt traci ważność po zdarzeniu rozłączenia.</summary>
    public void Kick(string reason = "")
    {
        ArgumentNullException.ThrowIfNull(reason);
        Native.Kick(Id, reason);
    }
    /// <summary>Banuje gracza. duration null oznacza ban permanentny; inaczej pełne minuty, co najmniej 1.</summary>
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
    /// <summary>Wiadomość na czacie tego gracza, wyświetlana jako wypowiedź sender.</summary>
    public void SendPlayerMessage(Player sender, ColorRgb color, string message)
    {
        ArgumentNullException.ThrowIfNull(sender); ArgumentNullException.ThrowIfNull(message);
        sender.EnsureUsable(Owner);
        Native.SendPlayerMessageToPlayer(sender.Id, Id, color.R, color.G, color.B, message);
    }
    /// <summary>Wysyła pakiet do klienta tego gracza (zdarzenie onPacket po stronie klienta).</summary>
    public void Send(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        EnsureUsable();
        packet.Send(Id, reliability);
    }
    /// <summary>Wysyła pakiet do wszystkich graczy, którym streamowany jest ten gracz.</summary>
    public void SendToStreamed(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        EnsureUsable();
        packet.SendStreamed(Id, reliability);
    }
}
