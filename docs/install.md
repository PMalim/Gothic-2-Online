# Install the Gothic Online C# plugin

For a new project, follow the [first game-mode guide](quickstart.md) to set up a local server, generate a project and enable hot reload.

Use an existing [Gothic 2 Online server](https://gitlab.com/gothic-online/platform/server/-/releases) and install the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) for the same operating system and architecture. On Windows, install the matching Microsoft Visual C++ Redistributable if the native module needs it.

The official G2O 0.4.2.0 Linux x64 server requires libcurl and an OpenSSL library that provides `OPENSSL_3.3.0`. Debian 13 provides these dependencies through `libcurl4t64` and `libssl3t64`.

1. Copy the package's `modules/`, `gamemodes/` and `scripts/` directories into the G2O server directory. Keep their relative paths.
2. Add this import inside the root `<server>` of the server's `config.xml`.

   ```xml
   <import src="scripts/csharp.xml" />
   ```

3. Start G2O from its server directory. The console should show `Loaded HelloGothic.Gamemode` and `C# game mode is ready.` Join the server and enter `/cs` or `/help` to try the example. Edit `gamemodes/HelloGothic.messages.json` to change the example's replies.

The XML import loads `g2o-csharp` with the correct architecture suffix and runs `scripts/bootstrap.nut`. Keep the native module and both managed SDK assemblies from the same package.

To try the in-game browser bridge, follow the [CEF example instructions](cef.md).

To create a new project from the unpacked SDK distribution, run `dotnet new install ./templates/gamemode`, then `dotnet new g2o-gamemode -n MyGame`. Add `--cef` for the optional panel. Publish the project with `dotnet publish -c Release -p:G2OHome=/path/to/sdk` and copy the publish directory into `gamemodes/MyGame/` on the server. Add `<import src="gamemodes/MyGame/scripts.xml" />` to the server configuration. For a CEF project, also add `<module src="CEF.dll" type="client" />` directly under the root `<server>`.

## Load your own game mode

Copy your published DLL, its `.deps.json` and its private dependencies to a directory under `gamemodes/`. Point the bootstrap at the DLL and the full name of the class that implements `IGamemode`.

```squirrel
csharpStart("gamemodes/MyGame/MyGame.dll", "MyGame.Gamemode", 1250);
```

The DLL path is relative to the server's working directory. Use code page `1250` for a Windows-1250 server or `65001` for UTF-8. Add a fourth argument of `true` to enable file watching and hot reload.

If startup fails, check the first module or .NET error in the G2O log. A missing `hostfxr` generally indicates a missing or mismatched .NET Runtime. A type-loading error usually points to the bootstrap's class name or incompatible SDK assemblies.
