using System.Text.Json;
using GothicOnline.Network;

namespace GothicOnline.Cef;

/// <summary>Typed JSON events between a C# game mode and the player's in-game CEF page.</summary>
public sealed partial class CefService
{
    private const int EventsPerSecond = 32;
    private readonly Server server;
    private readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web) { MaxDepth = 32 };
    private readonly Dictionary<string, Action<Player, string>> handlers = new(StringComparer.Ordinal);
    private readonly Dictionary<PlayerId, (long Second, int Count)> budgets = [];

    internal CefService(Server server)
    {
        this.server = server;
        server.Network.Register<CSharpCefServerMessage>();
        server.Network.On<CSharpCefClientMessage>(Receive,
            new PacketLimits(CefProtocol.MaximumPayloadBytes + CefProtocol.MaximumEventNameLength + 16));
        server.Events.PlayerDisconnected.Subscribe(e =>
        {
            budgets.Remove(e.Player.Id);
            CancelPlayerRequests(e.Player.Id);
        });
    }

    /// <summary>Subscribes to the page's ready event, including after a page reload.</summary>
    public IDisposable OnReady(Action<Player> handler)
    {
        Validate.Synchronous(handler);
        return Register(CefProtocol.ReadySignal, (player, _) => handler(player));
    }

    /// <summary>Handles one named event from JavaScript with a typed payload.</summary>
    public IDisposable On<T>(string name, Action<Player, T> handler)
    {
        CheckName(name);
        Validate.Synchronous(handler);
        return Register(name, (player, json) =>
        {
            T? payload;
            try { payload = JsonSerializer.Deserialize<T>(json, jsonOptions); }
            catch (JsonException) { return; }
            if (payload is not null) handler(player, payload);
        });
    }

    /// <summary>Sends a typed payload to one player's page.</summary>
    public void Send<T>(Player player, string name, T payload)
    {
        server.CheckThread();
        server.Network.Send(player, CreateMessage(name, payload));
    }

    /// <summary>Sends a typed payload to all connected clients using the CEF protocol.</summary>
    public void Broadcast<T>(string name, T payload)
    {
        server.CheckThread();
        server.Network.Broadcast(CreateMessage(name, payload));
    }

    private IDisposable Register(string name, Action<Player, string> handler)
    {
        server.CheckThread();
        if (!handlers.TryAdd(name, handler)) throw new ArgumentException($"A CEF handler for '{name}' is already registered.", nameof(name));
        return new Subscription(this, name);
    }

    private void Receive(Player player, CSharpCefClientMessage message)
    {
        if (!player.IsValid || message.Json.Length is 0 or > CefProtocol.MaximumPayloadBytes) return;
        if (message.Name is CefProtocol.ReadySignal or CefProtocol.CloseSignal)
        {
            if (message.Json != "{}") return;
        }
        else if (!message.Json.All(char.IsAscii)) return;
        if (message.Name is CefProtocol.ReadySignal or CefProtocol.CloseSignal) CancelPlayerRequests(player.Id);
        if (message.Name == CefProtocol.CloseSignal) return;
        if (message.Name == CefProtocol.CancelSignal)
        {
            if (message.Json.Length <= CefProtocol.MaximumEventNameLength + 2 && requests.ContainsKey(player.Id))
                ReceiveCancellation(player, message.Json);
            return;
        }
        handlers.TryGetValue(message.Name, out var handler);
        if (handler is null && message.Name is not (CefProtocol.ReadySignal or CefProtocol.RequestSignal))
            return;
        long second = server.Clock.Elapsed.Ticks / TimeSpan.TicksPerSecond;
        if (!budgets.TryGetValue(player.Id, out var budget) || budget.Second != second) budget = (second, 0);
        if (budget.Count >= EventsPerSecond) return;
        budgets[player.Id] = (second, budget.Count + 1);
        if (message.Name == CefProtocol.RequestSignal) ReceiveRequest(player, message.Json);
        handler?.Invoke(player, message.Json);
    }

    private CSharpCefServerMessage CreateMessage<T>(string name, T payload)
    {
        CheckName(name);
        return EncodeMessage(name, payload);
    }

    private CSharpCefServerMessage EncodeMessage<T>(string name, T payload)
    {
        // The default JSON encoder escapes Unicode so the payload survives either G2O code page.
        string json = JsonSerializer.Serialize(payload, jsonOptions);
        if (json.Length > CefProtocol.MaximumPayloadBytes)
            throw new ArgumentException($"CEF JSON exceeds {CefProtocol.MaximumPayloadBytes} bytes.", nameof(payload));
        return new CSharpCefServerMessage(name, json);
    }

    private static void CheckName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!CefProtocol.IsEventName(name)) throw new ArgumentException("Expected 1–64 ASCII letters, digits or . _ - : characters.", nameof(name));
    }

    private sealed class Subscription(CefService service, string name) : IDisposable
    {
        private CefService? owner = service;
        public void Dispose()
        {
            if (owner is not { } current) return;
            if (!current.server.IsDisposed)
            {
                current.server.CheckThread();
                current.handlers.Remove(name);
            }
            owner = null;
        }
    }
}
