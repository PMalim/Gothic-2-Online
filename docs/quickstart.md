# Build and run your first C# game mode

This guide creates a `MyGame` project, runs it on a local Gothic 2 Online 0.4.2.0 server, and publishes a change while the server is running.

## 1. Set up your development directory

Install the x64 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on the machine where you write and publish the game mode. The SDK includes the runtime. A separate server machine needs the x64 .NET 10 Runtime.

Download the Windows x64 or Linux x64 [Gothic Online C# SDK package](https://github.com/PMalim/Gothic-2-Online/releases/latest) and the official [G2O 0.4.2.0 server](https://gitlab.com/gothic-online/platform/server/-/releases/0.4.2.0) for the same platform. On Linux, the G2O server needs libcurl and an OpenSSL library that provides `OPENSSL_3.3.0`. Debian 13 provides these libraries through `libcurl4t64` and `libssl3t64`.

Create a working directory with two subdirectories. Unpack the C# SDK into `sdk/` and the official G2O server into `server/`. Put the server executable directly inside `server/`. If the archive already contains a top-level server folder, use its contents.

```text
g2o-dev/
  sdk/
    modules/
    templates/
    tools/
  server/
    config.xml
    data.xml
    default/
    G2O_Server.x64.exe    # Windows. On Linux the executable has no .exe suffix.
```

Copy `Multiplayer/data.xml` from the Gothic II client installation you will connect with into the server root. If you have to generate it, start the official server with its default configuration and `<debug>true</debug>`. Join with the client, open its developer console with **Ctrl + tilde**, and run `generate data`. Stop that server before continuing. [G2O server setup](https://gitlab.com/gothic-online/platform/server/-/blob/0.4.2.0/README.md) · [Client console commands](https://docs.gothic-online.com/0.4.1/client-manual/console-commands/#generate-data)

## 2. Create and publish the project

Run these commands in PowerShell 7 from `g2o-dev/` on Windows or Linux.

```powershell
dotnet --list-sdks

$Sdk = (Resolve-Path ./sdk).Path
$Server = (Resolve-Path ./server).Path
$Project = Join-Path (Get-Location).Path 'MyGame'
$GameMode = Join-Path $Server 'gamemodes/MyGame'

dotnet new install "$Sdk/templates/gamemode"
dotnet new g2o-gamemode -n MyGame -o $Project
Copy-Item -LiteralPath "$Sdk/modules" -Destination $Server -Recurse -Force
```

Open `MyGame/MyGame.csproj` in an editor with .NET 10 support. The template gives you these files.

| File | Purpose |
| --- | --- |
| `MyGame.csproj` | References the SDK and generates `protocol.g.nut` when you publish. |
| `Gamemode.cs` | The `MyGame.Gamemode` class. Register events and commands in `Start(Server server)`. |
| `GameSettings.cs` and `gamemode.json` | The typed settings and their values, including the text returned by `/hello`. |
| `bootstrap.nut` | Tells G2O which DLL and C# class to start. |
| `scripts.xml` | Loads the native plugin, the bootstrap and the generated client protocol. |

For this minimal game mode, add this line inside `Start` in `Gamemode.cs` so joining players spawn into the world.

```csharp
server.Events.PlayerJoined.Subscribe(e => e.Player.Spawn());
```

In the source `bootstrap.nut`, set the fourth argument of the existing `csharpStart` call to `true`. Keep the shutdown handler supplied by the template.

```squirrel
csharpStart("gamemodes/MyGame/MyGame.dll", "MyGame.Gamemode", 1250, true);
```

The path is relative to the official server's working directory. The type name includes the C# namespace. The third argument sets the bridge's text encoding. Keep `1250` for the template's Windows-1250 setup, or use `65001` for a UTF-8 setup.

Publish directly to the directory that the bootstrap expects.

```powershell
dotnet publish "$Project/MyGame.csproj" -c Debug "-p:G2OHome=$Sdk" -o $GameMode
```

`G2OHome` points to the complete unpacked SDK. You can also set `$env:G2O_HOME = $Sdk` before launching your editor or building in that shell. Use the same SDK release for the project reference and the server's `modules/`.

## 3. Configure and run the server

In the fresh G2O server directory, set the root `server/config.xml` to the following. The official archive supplies `mds.xml`, `faceani.xml` and the default scripts. The default scripts include chat so you can test commands in-game.

```xml
<server>
    <config public="false" host_name="MyGame development" max_slots="4" port="28970" />
    <master url="https://api.gothic-online.com" />
    <version build="0" />
    <world name="NEWWORLD\NEWWORLD.ZEN" />
    <data src="data.xml" />
    <mds src="mds.xml" />
    <faceani src="faceani.xml" />
    <import src="default/scripts.xml" />
    <import src="gamemodes/MyGame/scripts.xml" />
</server>
```

| Setting | What to edit |
| --- | --- |
| `host_name`, `port`, `max_slots` | The server name, connection port and player limit. `public="false"` keeps the development server off the public list. |
| `world`, `data`, `mds`, `faceani` | The starting world and the data files that describe the game's instances and animations. Keep them compatible with the client. |
| Game-mode `import` | The published `scripts.xml`. For an existing server, replace an earlier C# startup import so only one bootstrap starts the game mode. |

Open a second terminal at `g2o-dev/` so you can keep using the first one to publish.

**Windows**

```powershell
Set-Location ./server
.\G2O_Server.x64.exe
```

**Linux**

```bash
cd server
chmod +x G2O_Server.x64
if [ -f crashpad_handler ]; then chmod +x crashpad_handler; fi
./G2O_Server.x64
```

In the server log, look for `Loaded MyGame.Gamemode from MyGame.dll`. Join `127.0.0.1:28970` from a matching G2O client on the same machine. Open chat with **T** and try **/hello** or **/help**.

## 4. Publish a change with hot reload

Add a second command inside the `Gamemode` class. This example uses the greeting from `gamemode.json`.

```csharp
[Command("welcome")]
private string? Welcome(Player player) => settings.Greeting;
```

With the server running, repeat the publish command in your development terminal.

```powershell
dotnet publish "$Project/MyGame.csproj" -c Debug "-p:G2OHome=$Sdk" -o $GameMode
```

Wait for `Loaded MyGame.Gamemode from MyGame.dll (hot reload)` in the server log, then try **/welcome**. Hot reload waits for changes to published DLLs. A JSON-only edit can be applied by calling `csharpReload()` from server-side Squirrel, calling `server.RequestReload()` from C# on the game thread, or restarting the server. Edit the project copy of `gamemode.json` and publish it so the change is part of future builds.

To step through C# code, attach your editor's managed debugger to the G2O server process using the PID printed in the load message. Publish the `Debug` configuration so the debugger has the project's symbols.

Treat G2O's root configuration, server imports and changes to client scripts or resources as separate from the C# reload. For this development setup, restart the server and reconnect the client after changing those files.

Connected players stay connected when the C# game mode reloads, and `PlayerJoined` does not run again for them. If you track per-player state, restore it in `Start` and use `server.IsHotReload` with `server.Players` to rebuild your state for already connected players. The host can retry the last working binaries after a failed reload. Configuration is read from the deployed directory, so fix an invalid `gamemode.json` before trying again.

## 5. Add configuration or CEF

Keep player-facing messages in the game's `gamemode.json`. To add a setting, add a property to `GameSettings`, put its value in the JSON file, and read it from the `settings` instance. Keep the template's source-generated JSON context so a previous game-mode assembly can unload during hot reload.

For a browser panel, start a project with `dotnet new g2o-gamemode -n MyGame --cef` instead. Install the CEF module on the game client and put this declaration directly in the root `config.xml`, before the game-mode import.

```xml
<module src="CEF.dll" type="client" />
```

The CEF template publishes `Cef/PANEL.ZIP` and the matching client scripts. After connecting, open the panel with **F6**. [CEF setup and message bridge](cef.md)

To add custom NPCs, models or textures, follow the [creature and VDF guide](creatures-and-vdf.md).

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Build cannot find the SDK or ProtocolGen | Check that `G2OHome` points to the unpacked SDK root with both `modules/` and `tools/`. |
| Server cannot load hostfxr or the native module | Check the x64 .NET runtime, the SDK's `modules/` layout and the official server's native library requirements. |
| G2O starts but the game mode does not load | Check the first error in the server log, the bootstrap's DLL path and the fully qualified class name. |
| Client fails while loading game data | Check that `data.xml` exists beside the root config and was generated by a matching client. |
| Publishing does not trigger a reload | Check that the **deployed** bootstrap has `true` as its fourth argument and that publish writes to the DLL's directory. Restart once after enabling the watcher. |
