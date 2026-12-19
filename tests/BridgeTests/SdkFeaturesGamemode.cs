using GothicOnline;
using GothicOnline.Api;
using GothicOnline.Commands;
using GothicOnline.Network;

namespace BridgeTests;

public enum TestKind { None, Melee, Magic }

[Message(7)]
public sealed record TestMessage(int Number, string Text, float Ratio, bool Flag, Position Where, ColorRgb Tint, TestKind Kind,
    int[] Values, List<string> Names, ItemInstance Item, byte Small, short Mid, ushort UMid, uint Big, sbyte Tiny);

[Message(9)]
public sealed record LimitedMessage(int Value);

/// <summary>Timers/async, attribute commands and the typed protocol (tests/native/sdk-features.nut).</summary>
public sealed class SdkFeaturesGamemode : IGamemode
{
    private Server server = null!;
    private int everyCount;
    private (Player Caller, Player Target, ItemInstance Item, int Amount)? lastGive;
    private WeaponMode? lastMode;

    public void Start(Server server)
    {
        this.server = server;
        Timers();
        Commands();
        Protocol();
        Diagnostics();
        Mark("started");
    }

    private void Diagnostics()
    {
        var snapshot = server.Diagnostics.Snapshot();
        Check(snapshot.ProcessId == Environment.ProcessId && snapshot.GameThreadId > 0 && snapshot.GameThreadId == server.Diagnostics.GameThreadId, "diagnostics ids");
        Check(snapshot.WorkingSetBytes > 0 && snapshot.ManagedHeapBytes > 0 && snapshot.ProcessThreads > 0, "diagnostics memory");
        Check(snapshot.EventSubscriptions >= snapshot.EventGroups && snapshot.EventGroups > 0 && snapshot.Timers > 0, "diagnostics SDK counters");
        Check(snapshot.ToString().Contains($"TID {snapshot.GameThreadId}"), "diagnostics text");
        server.Diagnostics.LogSnapshot();
        string path = Path.Combine(Path.GetTempPath(), $"g2o-csharp-test-{Guid.NewGuid():N}.dmp");
        try
        {
            Check(server.Diagnostics.WriteDump(path) == path, "dump path");
            using var file = File.OpenRead(path);
            var header = new byte[4];
            file.ReadExactly(header);
            // Windows: minidump (MDMP); Linux: createdump writes an ELF core file.
            byte[] magic = OperatingSystem.IsWindows() ? "MDMP"u8.ToArray() : [0x7F, (byte)'E', (byte)'L', (byte)'F'];
            Check(header.SequenceEqual(magic) && file.Length > 1024 * 1024, "full memory dump written");
        }
        finally { File.Delete(path); }
    }

    private void Mark(string name) => server.Scripting.Call("mark", name);
    private bool Marked(string name) => server.Scripting.Call<bool>("marked", name);

    private void Timers()
    {
        Throws<ArgumentOutOfRangeException>(() => server.Timers.Every(TimeSpan.Zero, () => { }));
        server.Timers.After(TimeSpan.FromMilliseconds(100), () => Mark("after100"));
        var every = server.Timers.Every(TimeSpan.FromMilliseconds(50), () => everyCount++);
        var cancelled = server.Timers.After(TimeSpan.FromMilliseconds(50), () => Mark("cancelled-fired"));
        cancelled.Dispose();
        server.Timers.After(TimeSpan.FromMilliseconds(300), () => { every.Cancel(); server.Scripting.Call("setValue", "everyCount", everyCount); });
        server.Run(async () =>
        {
            await server.NextTick();
            Mark("nextTick");
            await server.Delay(TimeSpan.FromMilliseconds(200));
            Mark("delay");
            int value = await Task.Run(() => 42); // completes on the thread pool...
            Check(value == 42, "Task.Run result.");
            Mark("back-on-game-thread"); // ...but this line runs on the game thread (CheckThread inside Scripting.Call)
            using var cancel = new CancellationTokenSource();
            Task delay = server.Delay(TimeSpan.FromSeconds(10), cancel.Token);
            Task.Run(cancel.Cancel).GetAwaiter().GetResult(); // Cancel on a worker before the simulated clock advances.
            try { await delay; } catch (TaskCanceledException) { Mark("delay-cancelled"); }
            throw new InvalidOperationException("expected async failure (logged by Server.Run)");
        });
    }

    private void Commands()
    {
        Throws<ArgumentException>(() => server.Commands.Register(new BadCommands()));
        server.Commands.Register(this);
        Throws<ArgumentException>(() => server.Commands.Register(this)); // duplicate names
        server.Scripting.Subscribe("checkCommands", _ =>
        {
            Check(lastGive is { } give && give.Target.Id.Value == 1 && give.Item == new ItemInstance("ITMW_SCHWERT1") && give.Amount == 3, "give parse");
            Check(lastMode == WeaponMode.OneHandedSword, "enum parse");
            Mark("commands");
        });
        server.Scripting.Subscribe("checkAlias", _ =>
        {
            Check(lastGive is { } give && give.Target.Id.Value == 1 && give.Amount == 1 && give.Item == new ItemInstance("ITFO_APPLE"), "alias + nick + default");
            Mark("alias");
        });
        server.Scripting.Subscribe("grant", _ => server.Commands.Permissions = (player, permission) => permission == "admin" && player.Id.Value == 0);
        server.Scripting.Subscribe("configureCommands", _ =>
        {
            server.Commands.HelpCommand = "commands";
            server.Commands.Messages = new CommandMessages
            {
                Usage = "syntax={0}",
                InvalidArgument = "error={0}:{1}",
                NoPermission = "denied={0}",
                Failed = "failed={0}",
                UnknownHelp = "unknown={0}",
                HelpHeader = "command-list",
                HelpEntry = "{0}",
                HelpEntryWithDescription = "{0} :: {1}",
                HelpAliases = "aliases={0}",
                ArgumentErrors = new()
                {
                    [CommandArgumentError.ExpectedInt32] = "integer",
                    [CommandArgumentError.ExpectedEnumValue] = "choose {0}",
                    [CommandArgumentError.MissingValue] = "missing {1}",
                    [CommandArgumentError.PlayerNotFoundByName] = "player missing",
                },
            };
        });
        server.Scripting.Subscribe("breakCommandTemplate", _ => server.Commands.Messages.InvalidArgument = "{2}");
    }

    [Command("give", Aliases = ["g"], Permission = "admin", Description = "Gives an item to a player")]
    private void Give(Player caller, Player target, ItemInstance item, int amount = 1) => lastGive = (caller, target, item, amount);

    [Command("say")]
    private string Say(Player caller, [Rest] string text) => "echo:" + text;

    [Command("mode")]
    private void Mode(Player caller, WeaponMode mode) => lastMode = mode;

    [Command("explode")]
    private void Explode(Player caller) => throw new InvalidOperationException("private handler error");

    [Command("wait")]
    private async Task Wait(Player caller, TimeSpan time)
    {
        await server.Delay(time);
        Mark("waited");
    }

    private sealed class BadCommands
    {
        [Command("bad")] private void NoPlayer(int value) { }
    }

    private void Protocol()
    {
        server.Network.Register<TestMessage>();
        server.Network.On<LimitedMessage>((player, message) => Mark($"limited-{player.Id.Value}-{message.Value}"), new PacketLimits(64, 1));
        Throws<ArgumentException>(() => server.Network.On<LimitedMessage>((_, _) => { }, new PacketLimits(32, 1)));
        Throws<ArgumentException>(() => server.Network.Register<UnsupportedMessage>());
        // Client script generated from the same C# type, compiled into this VM (client half of the test).
        string script = ProtocolScript.Generate([typeof(TestMessage)], server.Network.Channel, registerPacketHandler: false);
        Check(script.Contains("class TestMessage") && script.Contains("enum TestKind"), "generated script");
        GothicOnline.Scripting.GameObject? compiled = server.Invoke(Operation.Compile, 0, null, [script]) as GothicOnline.Scripting.GameObject;
        compiled?.Dispose();

        var sent = new TestMessage(123, "Caf\u00E9", 0.5f, true, new Position(1, 2, 3), new ColorRgb(10, 20, 30), TestKind.Magic,
            [1, -2, 3], ["a", "b"], new ItemInstance("ITMW_SCHWERT1"), 200, -300, 60000, 4000000000, -5);
        server.Network.Send(server.Players.Get(new PlayerId(0)), sent);

        server.Network.On<TestMessage>((player, message) =>
        {
            Check(player.Id.Value == 1, "sender");
            Check(message.Number == 5 && message.Text == "reply" && message.Kind == TestKind.Melee && message.Where == new Position(4, 5, 6), "client message fields");
            Check(message.Values.SequenceEqual([7, 8]) && message.Names.SequenceEqual(["x"]) && message.Tint == new ColorRgb(1, 2, 3), "client message lists");
            Check(message.Item == new ItemInstance("ITAR_PAL_H") && message.Big == 7u && message.Tiny == -1, "client message scalars");
            Mark("fromClient");
        });
    }

    [Message(8)]
    private sealed record UnsupportedMessage(DateTime When);

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
