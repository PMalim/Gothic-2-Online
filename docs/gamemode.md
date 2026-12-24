# Write a C# game mode

Start with the [first game-mode guide](quickstart.md) for a complete local setup, including the root server config and hot reload.

## Start with the project template

Install the template from the unpacked SDK distribution. The optional `--cef` flag includes a browser panel and a C# request handler.

```shell
dotnet new install /path/to/sdk/templates/gamemode
dotnet new g2o-gamemode -n MyGame --cef
cd MyGame
dotnet publish -c Release -p:G2OHome=/path/to/sdk
```

Use the full distribution as `G2OHome` so the publish step can find the SDK, protocol generator and CEF bridge. The publish directory contains the game mode and the generated client protocol. The CEF variant also contains `Cef/PANEL.ZIP`. Copy the publish directory's contents into `gamemodes/MyGame/` on the server and import `gamemodes/MyGame/scripts.xml` in the server configuration. Change the game mode's copy in `gamemode.json` and, for the CEF variant, `Cef/web/PANEL-TEXTS.JS`.

## Start with a class library

Create a .NET 10 class library. Reference the `GothicOnline.Server.dll` installed with the plugin. The host supplies this assembly at runtime.

```xml
<ItemGroup>
  <Reference Include="GothicOnline.Server"
             HintPath="../g2o-server/modules/csharp/GothicOnline.Server.dll"
             Private="false" />
</ItemGroup>
```

Add a public class with a public parameterless constructor. Register event handlers during `Start` and save any game-mode state you own during `Stop`. The host releases SDK subscriptions and timers when the game mode stops.

```csharp
using GothicOnline;

namespace MyGame;

public sealed class Gamemode : IGamemode
{
    public void Start(Server server)
    {
        server.Events.PlayerJoined.Subscribe(e =>
            e.Player.SendMessage(ColorRgb.Gold, $"Welcome, {e.Player.Name}!"));
    }
}
```

Publish the project and follow [the bootstrap instructions](install.md#load-your-own-game-mode).

```shell
dotnet publish -c Release -o publish
```

## Common SDK entry points

- `server.Players` and `server.Npcs` provide typed characters. Their IDs and properties map to the G2O server.
- `server.Events` exposes typed event payloads. Treat a cancellable event as valid only inside its synchronous handler.
- `server.Commands.Register(this)` discovers methods marked with `[Command]`. Methods take the calling `Player` first and may return `void`, a game-mode reply string or a `Task`.
- `server.Timers.After` and `server.Timers.Every` run on the game thread. Use `server.Run` for asynchronous work and `server.Post` to schedule work from a background thread.
- `server.Api` exposes lower-level typed bindings. Use `server.Scripting` when you need a custom Squirrel function or module.

The [sample game mode](../examples/HelloGothic/Gamemode.cs) shows a minimal command handler. To generate a Squirrel client script for a game mode using `[Message]` types, run this command from the SDK repository and load the resulting script as a client-side resource.

```shell
dotnet run --project tools/ProtocolGen -c Release -- path/to/MyGame.dll path/to/protocol.g.nut
```

## Configure command messages

The SDK sends automatic command replies only for templates supplied by the game mode. Omit a template or leave it empty to silence that reply. The game mode can read its templates from any configuration source and assign them during `Start` before registering commands.

```csharp
using GothicOnline.Commands;

// Inside Start(Server server):
server.Commands.Messages = server.LoadConfiguration<CommandMessages>("command-messages.json");
server.Commands.HelpCommand = "help";
server.Commands.Register(this);
```

Set `HelpCommand` to an available command name to enable built-in help. `/help` lists commands the player can use and `/help heal` shows details for one command. With no help name configured, the game mode can register its own help handler.

| Template | Values |
| --- | --- |
| `Usage`, `HelpEntry` | `{0}` is the generated command syntax. |
| `HelpEntryWithDescription` | `{0}` is the syntax and `{1}` is the game mode's command description. Falls back to `HelpEntry` when omitted. |
| `HelpHeader` | Plain text above the list. |
| `HelpAliases` | `{0}` is the alias list. |
| `NoPermission`, `Failed`, `UnknownHelp` | `{0}` is the command name without its leading slash. |
| `InvalidArgument` | `{0}` is the parameter name when available and `{1}` is the formatted detail from `ArgumentErrors`, or empty. |
| `ArgumentErrors` | Keys are `CommandArgumentError` names. `{0}` contains allowed enum values or matching player names when available and `{1}` is the parameter name when available. |

[HelloGothic's configuration](../examples/HelloGothic/HelloGothic.messages.json) includes the command templates and the game mode's own replies.

## Load game-mode files

Set `CopyToPublishDirectory` for configuration files and keep them beside the deployed assembly. `server.GamemodeDirectory` identifies that deployment directory during startup, hot reload and rollback. `GetGamemodePath` resolves a relative path there. `LoadConfiguration<T>` reads typed JSON and reports invalid configuration to the host when called during `Start`. Add C# `required` properties for mandatory values and validate game-specific constraints during startup.

The project template passes source-generated JSON metadata to `LoadConfiguration` so reflection caches cannot keep a previous copy of the game-mode assembly alive. Use that overload for your own configuration types when hot reload is enabled.

## Limit incoming packets

Supply a size and an optional rate limit when registering a typed handler. All handlers for the same message type share the limits. The size includes the three-byte channel and message header. The rate applies per connection per second of the server clock. Packets exceeding either limit are dropped before payload decoding.

```csharp
using GothicOnline.Network;

server.Network.On<InventoryRequest>(HandleInventory, new PacketLimits(maximumBytes: 512, messagesPerSecond: 5));
```

## Hot reload

With hot reload enabled in `csharpStart`, publish a new build to the game mode directory. The host waits for the files to settle, then restarts the game mode on the game thread. You can also request a reload through `server.RequestReload()` or Squirrel's `csharpReload()`. If the new build fails to start, the host attempts to start the previous working package.

On a reload, `Server.IsHotReload` is true. Existing players are still connected, so enumerate `server.Players` to reattach any per-player state. Persist state through `Stop` and restore it during `Start` when it needs to survive a reload.

## G2O compatibility and performance

The bindings target G2O 0.4.2.0. `server.Api.Sky.Raining` is read-only, and `server.Api.Server.SetServerDescription` accepts up to 8192 bytes on this engine version. Rebuild existing game modes against SDK 0.3 before upgrading. See the [API coverage report](api-coverage.md) for the binding surface.

The JSON UTF-8 bindings convert between UTF-8 JSON and the configured game code page. A Windows-1250 session rejects characters its Squirrel strings cannot represent. The UUID methods are for ordinary identifiers such as game objects and correlation IDs. See the [G2O 0.4.1 changelog](https://docs.gothic-online.com/0.4.1/changelog/).

When a game mode loads, the console reports the SDK version, native bridge ABI, .NET runtime, architecture and binding version. The native bridge probes the G2O event functions required to start the SDK. Game modes can use `server.SupportsG2OFunction("functionName")` for optional functions.

Use `server.Snapshot(...)` and `server.Npcs.Snapshot(...)` for bulk reads. The module fills a typed buffer in one bridge call and the SDK returns a separate copy of the snapshot.
