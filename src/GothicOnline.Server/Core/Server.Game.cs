using GothicOnline.Api;

namespace GothicOnline;

// Stan gry i świata (G2O 0.3.9: server-functions/game, streamer, waypoint oraz klasy świata).
public sealed partial class Server
{
    private BanList? bans;
    private WaypointService? waypoints;
    private GroundItemCollection? groundItems;
    private ServerApi Native { get { CheckThread(); return Api.Server; } }

    /// <summary>Opis serwera widoczny na liście serwerów.</summary>
    public string Description
    {
        get => Native.GetServerDescription();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!Native.SetServerDescription(value)) throw new GothicApiException("G2O rejected the server description.");
        }
    }
    /// <summary>Domyślny świat, do którego trafiają nowi gracze.</summary>
    public WorldName DefaultWorld { get => Native.GetServerWorld(); set => Native.SetServerWorld(value); }
    /// <summary>Czy serwer jest widoczny na publicznej liście.</summary>
    public bool IsPublic { get => Native.GetServerPublic(); set => Native.SetServerPublic(value); }
    public string Hostname { get { CheckThread(); return Api.Shared.GetHostname(); } }

    /// <summary>Aktualna godzina w świecie gry.</summary>
    public GameTime Time { get { WorldTime time = Native.GetTime(); return new GameTime(time.Hour, time.Minute); } }
    /// <summary>Aktualny dzień w świecie gry.</summary>
    public int Day => Native.GetTime().Day;
    /// <summary>Ustawia godzinę w świecie gry (dzień bez zmian).</summary>
    public void SetTime(GameTime time) => Call("setTime", time.Hour, time.Minute);
    /// <summary>Ustawia godzinę i dzień w świecie gry.</summary>
    public void SetTime(GameTime time, int day)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(day);
        Native.SetTime(time.Hour, time.Minute, day);
    }
    /// <summary>Długość doby gry w czasie rzeczywistym.</summary>
    public TimeSpan DayLength
    {
        get => TimeSpan.FromMilliseconds(Native.GetDayLength());
        set
        {
            if (value <= TimeSpan.Zero || value.TotalMilliseconds > float.MaxValue) throw new ArgumentOutOfRangeException(nameof(value), "Expected a positive day length.");
            Native.SetDayLength((float)value.TotalMilliseconds);
        }
    }
    /// <summary>Zamyka proces serwera z danym kodem wyjścia.</summary>
    public void Exit(int exitCode = 0) => Native.Exit(exitCode);

    /// <summary>Pogoda, deszcz i wiatr (klasa Sky z G2O).</summary>
    public Sky Sky { get { CheckThread(); return Api.Sky; } }
    public BanList Bans => bans ??= new BanList(this);
    public WaypointService Waypoints => waypoints ??= new WaypointService(this);
    public GroundItemCollection GroundItems => groundItems ??= new GroundItemCollection(this);

    /// <summary>Wyszukuje graczy i NPC w promieniu od punktu. includeHeight=false porównuje tylko X/Z.</summary>
    public IReadOnlyList<Character> FindNearby(Position center, Distance radius, WorldName world,
        VirtualWorldId virtualWorld = default, bool includeHeight = true)
    {
        CheckThread();
        using var position = new Vec3(this, center.X, center.Y, center.Z);
        int range = radius.Centimeters >= int.MaxValue ? int.MaxValue : (int)MathF.Ceiling(radius.Centimeters);
        EntityId[] ids = includeHeight
            ? Native.FindNearbyPlayers3d(position, range, world, virtualWorld)
            : Native.FindNearbyPlayers2d(position, range, world, virtualWorld);
        return CharactersFromIds(ids);
    }

    private static readonly int[] StateColumns =
    [
        ApiBindingIds.IsPlayerSpawned, ApiBindingIds.IsPlayerDead, ApiBindingIds.GetPlayerHealth, ApiBindingIds.GetPlayerMaxHealth,
        ApiBindingIds.GetPlayerPositionValue, ApiBindingIds.GetPlayerWorld, ApiBindingIds.GetPlayerVirtualWorld,
    ];
    /// <summary>
    /// Stan wielu postaci naraz: 7 odczytów na postać wykonuje moduł natywny w jednym przejściu przez most
    /// (zamiast 7 × N osobnych wywołań). Postać, której G2O już nie zna, ma <see cref="CharacterState.Exists"/> = false.
    /// </summary>
    public IReadOnlyList<CharacterState> Snapshot(IEnumerable<Character> characters)
    {
        CheckThread();
        ArgumentNullException.ThrowIfNull(characters);
        Character[] list = characters as Character[] ?? characters.ToArray();
        foreach (Character character in list)
        {
            ArgumentNullException.ThrowIfNull(character, nameof(characters));
            character.EnsureUsable(this);
        }
        if (list.Length == 0) return [];
        var runtime = Api.Runtime;
        object?[] raw = runtime.Batch(StateColumns, Array.ConvertAll(list, c => c.NativeId));
        try
        {
            var states = new CharacterState[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                int row = i * StateColumns.Length;
                int? health = runtime.Decode<int?>(raw[row + 2]);
                Vec3Value? position = runtime.Decode<Vec3Value?>(raw[row + 4]);
                states[i] = new CharacterState(list[i], health is not null && position is not null,
                    runtime.Decode<bool>(raw[row]), runtime.Decode<bool>(raw[row + 1]), health ?? 0, runtime.Decode<int?>(raw[row + 3]) ?? 0,
                    position is { } p ? Character.ToPosition(p) : default, runtime.Decode<WorldName?>(raw[row + 5]),
                    runtime.Decode<VirtualWorldId?>(raw[row + 6]) ?? VirtualWorldId.Default);
            }
            return states;
        }
        finally { ApiRuntime.Release(raw); }
    }

    /// <summary>Wysyła pakiet do wszystkich połączonych graczy.</summary>
    public void Broadcast(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        CheckThread();
        packet.SendToAll(reliability);
    }
}
