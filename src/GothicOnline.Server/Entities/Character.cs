using GothicOnline.Api;

namespace GothicOnline;

/// <summary>A character tied to one server session and entity lifetime. Destruction or disconnection invalidates the wrapper.</summary>
public abstract partial class Character
{
    internal Server Owner { get; }
    internal int NativeId { get; }
    private volatile bool valid = true;
    /// <summary>Whether this wrapper is still valid, including after the server session stops. This check is entirely managed.</summary>
    public bool IsValid => valid && !Owner.IsDisposed;
    /// <summary>The character's inventory, addressed by item instance.</summary>
    public Inventory Inventory { get; }
    /// <summary>The server tick on which this wrapper was created.</summary>
    internal long CreatedFrame { get; }
    internal Character(Server owner, int id)
    {
        Owner = owner;
        NativeId = id;
        Inventory = new Inventory(this);
        CreatedFrame = owner.Clock?.Frame ?? 0; // Clock is null while the Server itself is being constructed
    }
    internal void Invalidate() => valid = false;
    internal void EnsureUsable(Server? expectedOwner = null)
    {
        Owner.CheckThread();
        ObjectDisposedException.ThrowIf(!valid, this);
        if (expectedOwner is not null && !ReferenceEquals(Owner, expectedOwner))
            throw new ArgumentException("Characters belong to different server sessions.");
    }
    internal T Read<T>(string function) { EnsureUsable(); return Owner.Call<T>(function, NativeId); }
    internal void Write(string function, params object?[] args)
    {
        EnsureUsable();
        Owner.Call(function, [NativeId, ..args]);
    }

    /// <summary>The display name. It must contain text and may contain no NUL characters.</summary>
    public string Name { get => Read<string>("getPlayerName"); set => Write("setPlayerName", Validate.Text(value)); }

    public bool IsDead => Read<bool>("isPlayerDead");
    public bool IsSpawned => Read<bool>("isPlayerSpawned");

    /// <summary>Sets the automatic respawn delay. Use null to disable it or a delay of at least 1001 ms.</summary>
    public void SetRespawnDelay(TimeSpan? delay) => Write("setPlayerRespawnTime", delay is null ? 0 : Validate.Milliseconds(delay.Value, 1001));

    /// <summary>Spawns the configured character and makes it eligible for streaming.</summary>
    public void Spawn() => Write("spawnPlayer");

    public bool IsUnconscious => Native.IsPlayerUnconscious(Entity);
    /// <summary>Current respawn delay, or null when automatic respawning is disabled.</summary>
    public TimeSpan? GetRespawnDelay()
    {
        int milliseconds = Exists(Native.GetPlayerRespawnTime(Entity));
        return milliseconds <= 0 ? null : TimeSpan.FromMilliseconds(milliseconds);
    }
    /// <summary>Despawns the character while keeping its connection or NPC instance.</summary>
    public void Unspawn() => Native.UnspawnPlayer(Entity);
    /// <summary>Respawns the character immediately.</summary>
    public void Respawn() => Native.RespawnPlayer(Entity);
    public bool IsInvisible { get => Exists(Native.GetPlayerInvisible(Entity)); set => Native.SetPlayerInvisible(Entity, value); }
    public bool Collision { get => Exists(Native.GetPlayerCollision(Entity)); set => Native.SetPlayerCollision(Entity, value); }

    public override string ToString() => $"{GetType().Name}({NativeId}, valid={IsValid})";

    private protected ServerApi Native { get { EnsureUsable(); return Owner.Api.Server; } }
    internal EntityId Entity => new(NativeId);
    private protected T Exists<T>(T? value) where T : struct => value ?? throw Missing();
    private protected T ExistsRef<T>(T? value) where T : class => value ?? throw Missing();
    private GothicApiException Missing() => new($"G2O reports that {this} does not exist.");
    internal static Position ToPosition(Vec3 vector) { using (vector) return new Position(vector.X, vector.Y, vector.Z); }
    internal static Position ToPosition(Vec3Value vector) => new(vector.X, vector.Y, vector.Z);
}
