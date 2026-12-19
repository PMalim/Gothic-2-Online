using System.Buffers;
using GothicOnline.Api;

namespace GothicOnline;

// Game and world state from the G2O server API.
public sealed partial class Server
{
    private BanList? bans;
    private WaypointService? waypoints;
    private GroundItemCollection? groundItems;
    private ServerApi Native { get { CheckThread(); return Api.Server; } }

    /// <summary>The server description displayed in the server list.</summary>
    public string Description
    {
        get => Native.GetServerDescription();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!Native.SetServerDescription(value)) throw new GothicApiException("G2O rejected the server description.");
        }
    }
    /// <summary>The default world for newly connected players.</summary>
    public WorldName DefaultWorld { get => Native.GetServerWorld(); set => Native.SetServerWorld(value); }
    /// <summary>Whether the server appears in the public list.</summary>
    public bool IsPublic { get => Native.GetServerPublic(); set => Native.SetServerPublic(value); }
    public string Hostname { get { CheckThread(); return Api.Shared.GetHostname(); } }

    /// <summary>Current in-game time.</summary>
    public GameTime Time { get { WorldTime time = Native.GetTime(); return new GameTime(time.Hour, time.Minute); } }
    /// <summary>Current day in the game world.</summary>
    public int Day => Native.GetTime().Day;
    /// <summary>Sets the time of day while keeping the current day.</summary>
    public void SetTime(GameTime time) => Call("setTime", time.Hour, time.Minute);
    /// <summary>Sets the day and time in the game world.</summary>
    public void SetTime(GameTime time, int day)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(day);
        Native.SetTime(time.Hour, time.Minute, day);
    }
    /// <summary>Duration of a game day in real time.</summary>
    public TimeSpan DayLength
    {
        get => TimeSpan.FromMilliseconds(Native.GetDayLength());
        set
        {
            if (value <= TimeSpan.Zero || value.TotalMilliseconds > float.MaxValue) throw new ArgumentOutOfRangeException(nameof(value), "Expected a positive day length.");
            Native.SetDayLength((float)value.TotalMilliseconds);
        }
    }
    /// <summary>Stops the G2O process with the given exit code.</summary>
    public void Exit(int exitCode = 0) => Native.Exit(exitCode);

    /// <summary>Weather, rain and wind through the G2O Sky API.</summary>
    public Sky Sky { get { CheckThread(); return Api.Sky; } }
    public BanList Bans => bans ??= new BanList(this);
    public WaypointService Waypoints => waypoints ??= new WaypointService(this);
    public GroundItemCollection GroundItems => groundItems ??= new GroundItemCollection(this);

    /// <summary>Finds players and NPCs within the given radius. Set <c>includeHeight</c> to false to compare only X and Z.</summary>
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
    /// Reads several characters in one bridge call.
    /// A character absent from G2O has <see cref="CharacterState.Exists"/> set to false.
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
        if (Bridge.SupportsBufferedSnapshots) return SnapshotBuffered(list);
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

    private CharacterState[] SnapshotBuffered(Character[] characters)
    {
        NativeSnapshotRow[] buffer = ArrayPool<NativeSnapshotRow>.Shared.Rent(characters.Length);
        try
        {
            Span<NativeSnapshotRow> rows = buffer.AsSpan(0, characters.Length);
            for (int i = 0; i < rows.Length; i++) rows[i].EntityId = characters[i].NativeId;
            WorldName[] worlds = Bridge.ReadSnapshot(SnapshotKind.Characters, StateColumns, rows);
            var states = new CharacterState[characters.Length];
            for (int i = 0; i < states.Length; i++)
            {
                ref readonly NativeSnapshotRow row = ref rows[i];
                WorldName? world = row.WorldIndex == -1 ? null : worlds[row.WorldIndex];
                states[i] = new CharacterState(characters[i], row.Exists, row.IsSpawned, row.IsDead, row.Health,
                    row.MaxHealth, row.Position, world, new VirtualWorldId(row.ModeOrVirtualWorld));
            }
            return states;
        }
        finally { ArrayPool<NativeSnapshotRow>.Shared.Return(buffer); }
    }

    /// <summary>Sends a packet to all connected players.</summary>
    public void Broadcast(Packet packet, PacketReliability reliability = PacketReliability.ReliableOrdered)
    {
        ArgumentNullException.ThrowIfNull(packet);
        CheckThread();
        packet.SendToAll(reliability);
    }
}
