using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GothicOnline.Api;

namespace GothicOnline.Network;

/// <summary>Typowane wiadomości między trybem C# a skryptem klienta wygenerowanym z tych samych typów.</summary>
public sealed class NetworkService
{
    private readonly Server server;
    private readonly Dictionary<Type, MessageSchema> byType = [];
    private readonly Dictionary<ushort, MessageSchema> byId = [];
    private readonly Dictionary<ushort, List<Delegate>> handlers = [];
    private IDisposable? subscription;
    private byte channel = 250;
    internal NetworkService(Server server) => this.server = server;

    /// <summary>
    /// Pierwszy bajt (UInt8) każdego pakietu tego protokołu, zgodnie z konwencją identyfikatora pakietu w G2O.
    /// Pakiety z innym pierwszym bajtem są ignorowane. Musi być taki sam jak w wygenerowanym skrypcie klienta.
    /// </summary>
    public byte Channel { get => channel; set { server.CheckThread(); channel = value; } }
    public IReadOnlyCollection<Type> Messages => byType.Keys;

    public void Register<T>() => Register(typeof(T));
    /// <summary>Rejestruje wszystkie typy [Message] z assembly (np. trybu gry).</summary>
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

    /// <summary>Wysyła wiadomość do klienta gracza.</summary>
    public void Send<T>(Player player, T message, PacketReliability reliability = PacketReliability.ReliableOrdered) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(player);
        using var packet = Build(message);
        player.Send(packet, reliability);
    }
    /// <summary>Wysyła wiadomość do wszystkich połączonych graczy.</summary>
    public void Broadcast<T>(T message, PacketReliability reliability = PacketReliability.ReliableOrdered) where T : notnull
    {
        using var packet = Build(message);
        server.Broadcast(packet, reliability);
    }
    /// <summary>Obsługa wiadomości T od klienta. Wiadomość jest zwykłym obiektem C# i można ją przechowywać.</summary>
    public IDisposable On<T>(Action<Player, T> handler) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        Validate.Synchronous(handler);
        Register<T>();
        var schema = byType[typeof(T)];
        if (!handlers.TryGetValue(schema.Id, out var list)) handlers.Add(schema.Id, list = []);
        list.Add(handler);
        subscription ??= server.Events.PacketReceived.Subscribe(Receive);
        return new Removal(() => list.Remove(handler));
    }
    /// <summary>Skrypt klienta (.nut) dla zarejestrowanych wiadomości i bieżącego kanału.</summary>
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
