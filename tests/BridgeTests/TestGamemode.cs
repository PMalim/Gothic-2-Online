using GothicOnline;
using GothicOnline.Scripting;

namespace BridgeTests;

public sealed class TestGamemode : IGamemode
{
    private Server server = null!;

    public void Start(Server server)
    {
        this.server = server;
        Equal(42, server.Scripting.Constant<int>("BRIDGE_CONST"));
        Equal(2_000_000_000, server.Scripting.Call<int>("bridgeEcho", 2_000_000_000));
        Equal(true, server.Scripting.Call<bool>("bridgeEcho", true));
        Equal(1.25, server.Scripting.Call<double>("bridgeEcho", 1.25));
        Throws<GothicApiContractException>(() => server.Scripting.Call<bool>("bridgeEcho", 1));
        Throws<GothicApiContractException>(() => server.Scripting.Call<int>("bridgeEcho", "123"));
        Throws<GothicApiContractException>(() => server.Scripting.Call<int>("bridgeEcho", 1.25));
        Throws<GothicApiContractException>(() => server.Scripting.Call<float>("bridgeEcho", true));
        Throws<GothicApiException>(() => server.Scripting.Call("bridgeEcho", double.MaxValue));
        Throws<ArgumentOutOfRangeException>(() => server.Scripting.Call("bridgeEcho", double.NaN));
        Throws<ArgumentException>(() => server.Scripting.Call("bridgeEcho", WeaponMode.Bow));
        const string text = "CP1250 \u010C\u0158\u017D ' \" \\ \0 end";
        Equal(text, server.Scripting.Call<string>("bridgeEcho", text));
        Equal<string?>(null, server.Scripting.Call<string?>("bridgeEcho", new object?[] { null }));
        var array = server.Scripting.Call<object?[]>("bridgeEcho", new object?[] { new object?[] { 1, "two", null, false } });
        Equal(4, array.Length); Equal(1L, array[0]); Equal("two", array[1]); Equal<object?>(null, array[2]); Equal(false, array[3]);
        using (var table = server.Scripting.Call<GameObject>("bridgeEcho", new Dictionary<string, object?> { ["answer"] = 42, ["items"] = new[] { 2, 3 } }))
        {
            Equal(42, table.Get<int>("answer"));
            table.Set("answer", 43); Equal(43, table.Get<int>("answer"));
            Equal(3L, table.Get<object?[]>("items")[1]);
        }
        using (var probe = server.Scripting.Create("Probe", 10))
        {
            Equal(15, probe.Call<int>("add", 5));
            Equal(15, probe.Get<int>("value"));
            probe.Set("value", 20); Equal(20, probe.Get<int>("value"));
            Equal(21, probe.Call<int>("add", 1));
        }
        var disposed = server.Scripting.Create("Probe", 1);
        disposed.Dispose();
        Throws<ObjectDisposedException>(() => disposed.Get<int>("value"));
        Throws<InvalidOperationException>(() => server.Scripting.Call("functionThatDoesNotExist"));
        Throws<ArgumentException>(() => server.Scripting.Call("bridgeEcho", new object()));
        Throws<InvalidOperationException>(() => server.Scripting.Subscribe("invalidEvent", _ => { }));
        Equal(7, server.Scripting.Call<int>("bridgeEcho", 7));

        Task.Run(() =>
        {
            Throws<InvalidOperationException>(() => server.Scripting.Call("bridgeEcho", 7));
            server.Post(s => s.Scripting.Call("bridgePosted"));
        }).GetAwaiter().GetResult();

        var backgroundObject = server.Scripting.Create("Probe", 0);
        Task.Run(backgroundObject.Dispose).GetAwaiter().GetResult();
        Equal(8, server.Scripting.Call<int>("bridgeEcho", 8));

        server.Scripting.Subscribe("onInit", _ => server.Scripting.Call("bridgeRecord", "init"));
        server.Scripting.Subscribe("bridgeTestEvent", _ => throw new InvalidOperationException("Expected test handler failure."), 1);
        server.Scripting.Subscribe("bridgeTestEvent", e =>
        {
            Equal(17, e.Get<int>(0)); Equal("payload", e.Get<string>(1));
            server.Scripting.Call("bridgeRecord", "event");
            Throws<InvalidOperationException>(() => server.Scripting.Call("csharpStop"));
        }, 2);
        server.Scripting.Subscribe("onPlayerCommand", e =>
        {
            Equal(5, e.Get<int>(0)); Equal("test", e.Get<string>(1)); Equal("params", e.Get<string>(2));
            e.Cancel();
        });
        var subscription = server.Scripting.Subscribe("removedEvent", _ => throw new Exception("Removed callback executed."));
        subscription.Dispose(); subscription.Dispose();
        server.Log("Managed bridge assertions passed.");
    }

    public void Stop() => server.Scripting.Call("bridgeRecord", "stop");

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}.");
    }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}

public sealed class FailingGamemode : IGamemode
{
    public void Start(Server server)
    {
        server.Scripting.Subscribe("failureEvent", _ => { });
        throw new InvalidOperationException("Expected initialization failure.");
    }
}
