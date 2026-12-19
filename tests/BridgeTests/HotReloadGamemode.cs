using GothicOnline;
using GothicOnline.Commands;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BridgeTests;

/// <summary>Hot reload: csharpReload(), Server.RequestReload() and the file watcher (tests/native/hot-reload.nut).</summary>
public sealed class HotReloadGamemode : IGamemode
{
    private Server server = null!;

    public void Start(Server server)
    {
        this.server = server;
        // Every SDK feature that keeps per-type state is used, so the unload check below covers it.
        server.Network.Register<TestMessage>();
        server.Network.On<TestMessage>((_, _) => { });
        server.Commands.Register(this);
        // Loaded from memory: the DLL on disk must stay writable for the next build.
        string path = server.Scripting.Call<string>("assemblyFile");
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        if (server.GamemodeDirectory != Path.GetDirectoryName(Path.GetFullPath(path))
            || server.LoadConfiguration("reload-settings.json", ReloadJson.Default.ReloadSettings).Value != 42)
            throw new InvalidOperationException("Configuration was not loaded from the deployed directory.");
        if (!server.Compatibility.BufferedSnapshots || server.SupportsG2OFunction("getTickCount") != true
            || server.SupportsG2OFunction("notARealGothicFunction") != false)
            throw new InvalidOperationException("G2O function discovery returned unexpected results.");
        try
        {
            server.GetGamemodePath("../outside.json");
            throw new InvalidOperationException("Configuration accepted a path outside the game-mode directory.");
        }
        catch (ArgumentException) { }
        server.Events.PlayerMessage.Subscribe(_ => { });
        server.Timers.Every(TimeSpan.FromMilliseconds(50), () => { });
        server.Scripting.Subscribe("requestReload", _ => server.RequestReload());
        server.Scripting.Subscribe("touchAssembly", _ => File.SetLastWriteTimeUtc(path, DateTime.UtcNow));
        if (server.Scripting.Call<bool>("failStart")) throw new InvalidOperationException("Intentional reload failure.");
        server.Scripting.Call("started", server.IsHotReload, server.Diagnostics.PreviousVersionUnloaded);
    }

    [Command("hr")]
    private string Ping(Player caller) => "pong";

    public void Stop() => server.Scripting.Call("stopped");

}

internal sealed record ReloadSettings(int Value);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ReloadSettings))]
internal sealed partial class ReloadJson : JsonSerializerContext;
