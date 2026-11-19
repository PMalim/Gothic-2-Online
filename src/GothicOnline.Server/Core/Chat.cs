namespace GothicOnline;

public sealed class Chat
{
    private readonly Server server;
    internal Chat(Server server) => this.server = server;
    public void Broadcast(ColorRgb color, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        server.Call("sendMessageToAll", color.R, color.G, color.B, message);
    }
    public void BroadcastPlayerMessage(Player player, ColorRgb color, string message)
    {
        ArgumentNullException.ThrowIfNull(player); ArgumentNullException.ThrowIfNull(message);
        player.EnsureUsable(server);
        server.Call("sendPlayerMessageToAll", player.Id.Value, color.R, color.G, color.B, message);
    }
}
