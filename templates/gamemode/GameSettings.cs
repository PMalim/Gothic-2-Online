using GothicOnline.Commands;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GothicGamemode;

public sealed class GameSettings
{
    public string? HelpCommand { get; init; }
    public CommandMessages Commands { get; init; } = new();
    public string? Greeting { get; init; }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GameSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
