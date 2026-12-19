using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using GothicOnline;
using GothicOnline.Commands;

namespace HelloGothic;

public sealed class Gamemode : IGamemode
{
    private Server server = null!;
    private GameTexts texts = new();

    public void Start(Server server)
    {
        this.server = server;
        const string filename = "HelloGothic.messages.json";
        if (File.Exists(server.GetGamemodePath(filename))) texts = server.LoadConfiguration(filename, HelloJson.Default.GameTexts);

        server.Commands.HelpCommand = texts.HelpCommand;
        server.Commands.Messages = texts.Commands;
        server.Commands.Register(this);

        // Start registers handlers. G2O raises Initialized after startup.
        if (texts.Ready is { } ready) server.Events.Initialized.Subscribe(() => server.Log(ready));
        server.Events.PlayerJoined.Subscribe(e => server.Log($"Player {e.Player.Id} joined."));
    }

    [Command("cs")]
    private void Greet(Player player)
    {
        if (!string.IsNullOrWhiteSpace(texts.Greeting))
            player.SendMessage(ColorRgb.Gold, string.Format(CultureInfo.InvariantCulture, texts.Greeting, player.Name));
    }

    [Command("heal")]
    private void Heal(Player player)
    {
        player.Health = player.MaxHealth;
        if (!string.IsNullOrWhiteSpace(texts.Healed)) player.SendMessage(ColorRgb.Green, texts.Healed);
    }

    public void Stop() => server.Log("Stopping the C# game mode.");

}

internal sealed class GameTexts
{
    public string? HelpCommand { get; init; }
    public CommandMessages Commands { get; init; } = new();
    public string? Ready { get; init; }
    public string? Greeting { get; init; }
    public string? Healed { get; init; }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GameTexts))]
internal sealed partial class HelloJson : JsonSerializerContext;
