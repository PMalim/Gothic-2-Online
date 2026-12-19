using GothicOnline;

namespace CefHello;

public sealed class Gamemode : IGamemode
{
    public void Start(Server server)
    {
        var cef = server.Cef;
        cef.OnReady(player => cef.Send(player, "demo.ready", new { player = player.Name }));
        cef.OnRequest<Ping, Ping>("demo.ping", (_, ping, _) => Task.FromResult(ping));
    }

    public sealed record Ping(int Number);
}
