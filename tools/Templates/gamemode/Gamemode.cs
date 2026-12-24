using GothicOnline;
using GothicOnline.Commands;

namespace GothicGamemode;

public sealed partial class Gamemode : IGamemode
{
    private GameSettings settings = null!;

    public void Start(Server server)
    {
        settings = server.LoadConfiguration("gamemode.json", SettingsJson.Default.GameSettings);
        server.Commands.HelpCommand = settings.HelpCommand;
        server.Commands.Messages = settings.Commands;
        server.Commands.Register(this);
        ConfigureCef(server);
    }

    [Command("hello")]
    private string? Greet(Player player) => settings.Greeting;

    partial void ConfigureCef(Server server);
}
