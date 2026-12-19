using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GothicOnline.Api;

namespace GothicOnline.Network;

/// <summary>Typed packets shared by a C# game mode and its generated client script.</summary>
public sealed class NetworkService
{
    private readonly Server server;
    private readonly Dictionary<Type, MessageSchema> byType = [];
    private readonly Dictionary<ushort, MessageSchema> byId = [];
    private readonly Dictionary<ushort, List<Delegate>> handlers = [];
    private readonly Dictionary<ushort, IncomingPacketPolicy> packetPolicies = [];
    private IDisposable? subscription;
    private IDisposable? disconnectSubscription;
    private byte channel = 250;
    internal NetworkService(Server server) => this.server = server;

    /// <summary>
    /// The first byte of each packet belonging to this protocol, following the G2O packet ID convention.
    /// Set it to the value used by the generated client script.
    /// </summary>
    public byte Channel { get => channel; set { server.CheckThread(); channel = value; } }
    public IReadOnlyCollection<Type> Messages => byType.Keys;

    public void Register<T>() => Register(typeof(T));
    /// <summary>Registers every message type in the assembly.</summary>
    public void Register(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (var type in MessageSchema.MessageTypes(assembly)) Register(type);
    }
    public void Register(Type type)
    {
        server.CheckThread();
        if (byType.ContainsKey(type)) return;
        var schema = MessageSchema.For(type);
        if (byId.TryGetValue(schema.Id, out var existing))
            throw new ArgumentException($"Message id {schema.Id} is used by {existing.Type.Name} and {type.Name}.");
        byType.Add(type, schema);
        byId.Add(schema.Id, schema);
    }

    /// <summary>Sends a typed message to the player's client.</summary>
    public void Send<T>(Player player, T message, PacketReliability reliability = PacketReliability.ReliableOrdered) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(player);
        using var packet = Build(message);
        player.Send(packet, reliability);
    }
    /// <summary>Broadcasts a typed message to connected players.</summary>
    public void Broadcast<T>(T message, PacketReliability reliability = PacketReliability.ReliableOrdered) where T : notnull
    {
        using var packet = Build(message);
        server.Broadcast(packet, reliability);
    }
    /// <summary>Handles a client message. The handler may retain the decoded managed object.</summary>
    public IDisposable On<T>(Action<Player, T> handler) where T : notnull
        => Subscribe(handler, null);

    /// <summary>Handles a client message with limits shared by all handlers of this message type.</summary>
    public IDisposable On<T>(Action<Player, T> handler, PacketLimits limits) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(limits);
        return Subscribe(handler, limits);
    }

    private IDisposable Subscribe<T>(Action<Player, T> handler, PacketLimits? limits) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        Validate.Synchronous(handler);
        Register<T>();
        var schema = byType[typeof(T)];
        if (limits is not null)
        {
            if (packetPolicies.TryGetValue(schema.Id, out var existing) && existing.Limits != limits)
                throw new ArgumentException($"Conflicting packet limits for {schema.Type.Name}.", nameof(limits));
            if (existing is null) packetPolicies.Add(schema.Id, new IncomingPacketPolicy(limits));
            if (limits.MessagesPerSecond is not null)
                disconnectSubscription ??= server.Events.PlayerDisconnected.Subscribe(e =>
                {
                    foreach (var policy in packetPolicies.Values) policy.Remove(e.Player.Id);
                });
        }
        if (!handlers.TryGetValue(schema.Id, out var list)) handlers.Add(schema.Id, list = []);
        list.Add(handler);
        subscription ??= server.Events.PacketReceived.Subscribe(Receive);
        return new Removal(() => list.Remove(handler));
    }
    /// <summary>Generates the client Squirrel script for the registered messages and channel.</summary>
    public string GenerateClientScript() => ProtocolScript.Generate(byType.Keys, channel);

    private Packet Build<T>(T message) where T : notnull
    {
        server.CheckThread();
        ArgumentNullException.ThrowIfNull(message);
        Register(message.GetType());
        var schema = byType[message.GetType()];
        var packet = new Packet(server);
        try
        {
            packet.WriteUInt8(channel);
            packet.WriteUInt16(schema.Id);
            schema.Write(packet, message);
            return packet;
        }
        catch { packet.Dispose(); throw; }
    }

    private void Receive(PacketReceivedEvent e)
    {
        if (e.Packet.ReadUInt8() != channel) return;
        ushort id = e.Packet.ReadUInt16();
        if (packetPolicies.TryGetValue(id, out var policy) &&
            !policy.Accept(e.Player.Id, e.Packet, server.Clock.Elapsed.Ticks / TimeSpan.TicksPerSecond)) return;
        if (!byId.TryGetValue(id, out var schema) || !handlers.TryGetValue(id, out var list) || list.Count == 0)
        {
            server.Log($"Protocol: no handler for message id {id} from player {e.Player.Id}.");
            return;
        }
        object message;
        try { message = schema.Read(e.Packet); }
        catch (Exception error) when (error is GothicApiException or ArgumentException or InvalidCastException)
        {
            server.Log($"Protocol: malformed {schema.Type.Name} from player {e.Player.Id}: {error.Message}");
            return;
        }
        foreach (var handler in list.ToArray())
        {
            try { handler.DynamicInvoke(e.Player, message); }
            catch (TargetInvocationException error) { server.Log($"Protocol handler for {schema.Type.Name} failed: {error.InnerException}"); }
        }
    }

    private sealed class Removal(Action remove) : IDisposable
    {
        private Action? remove = remove;
        public void Dispose() { remove?.Invoke(); remove = null; }
    }
}
