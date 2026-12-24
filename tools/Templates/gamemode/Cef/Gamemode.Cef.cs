using GothicOnline;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GothicGamemode;

public sealed partial class Gamemode
{
    partial void ConfigureCef(Server server)
    {
        server.Cef.OnRequest<Ping, Ping>("panel.ping", (_, ping, _) => Task.FromResult(ping),
            PanelJson.Default.Ping, PanelJson.Default.Ping);
    }

    public sealed record Ping(int Number);
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Gamemode.Ping))]
internal sealed partial class PanelJson : JsonSerializerContext;
