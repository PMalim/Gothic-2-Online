using GothicOnline;
using GothicOnline.Cef;

namespace BridgeTests;

public sealed class CefGamemode : IGamemode
{
    public void Start(Server server)
    {
        using var script = server.Invoke(Operation.Compile, 0, null,
            [CefProtocol.Generate(registerPacketHandler: false)]) as GothicOnline.Scripting.GameObject;
        var cef = server.Cef;
        var removable = cef.On<Payload>("test.removed", (_, _) => throw new InvalidOperationException("Removed CEF handler ran."));
        removable.Dispose();
        cef.OnReady(player => cef.Send(player, "test.ready", new { player = player.Id.Value }));
        cef.On<Payload>("test.echo", (player, payload) => cef.Send(player, "test.reply", payload));
        cef.OnRequest<Request, Payload>("test.request", async (_, request, cancellation) =>
        {
            Task delay = server.Delay(TimeSpan.FromMilliseconds(request.Delay), cancellation);
            using var registration = cancellation.Register(() => server.Scripting.Call("cancelled", request.Text));
            await delay;
            return new Payload(request.Text);
        });
        var first = server.Players.Get(new PlayerId(0));
        cef.Send(first, "test.early", new { text = "Caf\u00E9" });
        cef.Broadcast("test.broadcast", new { number = 11 });
    }

    public sealed record Payload(string Text);
    public sealed record Request(string Text, int Delay);
}
