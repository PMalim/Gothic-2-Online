using GothicOnline.Api;

namespace GothicOnline;

public abstract partial class Character
{
    /// <summary>Position in centimeters. The native module reads all three coordinates in one call.</summary>
    public Position Position
    {
        get => ToPosition(Exists(Native.GetPlayerPositionValue(Entity)));
        set => Native.SetPlayerPosition(Entity, value.X, value.Y, value.Z);
    }
    /// <summary>The ZEN world name, normalized to uppercase with Gothic path separators.</summary>
    public WorldName World { get => new(Read<string>("getPlayerWorld")); set => Write("setPlayerWorld", value.Value); }
    public VirtualWorldId VirtualWorld
    {
        get => new(Read<int>("getPlayerVirtualWorld"));
        set => Write("setPlayerVirtualWorld", value.Value);
    }
    public NpcInstance Instance { get => new(Read<string>("getPlayerInstance")); set => Write("setPlayerInstance", value.Value); }

    public void SetAngle(Angle angle, bool interpolate = true) => Write("setPlayerAngle", angle.Degrees, interpolate);
    public void TurnTowards(Position destination, bool interpolate = true)
    {
        Position origin = Position;
        float degrees = Owner.Call<float>("getVectorAngle", origin.X, origin.Z, destination.X, destination.Z);
        SetAngle(new Angle(degrees), interpolate);
    }

    /// <summary>Rotation around the Y axis. The setter interpolates. Call <c>SetAngle(angle, false)</c> for an immediate turn.</summary>
    public Angle Angle { get => new(Exists(Native.GetPlayerAngle(Entity))); set => SetAngle(value); }
    /// <summary>Unit vector pointing in the direction the character is facing.</summary>
    public Position Facing => ToPosition(Exists(Native.GetPlayerAtVectorValue(Entity)));
    /// <summary>Player or host camera position in centimeters.</summary>
    public Position CameraPosition => ToPosition(Exists(Native.GetPlayerCameraPositionValue(Entity)));
    public ChunkIndex Chunk
    {
        get { Vec2iValue chunk = Exists(Native.GetPlayerChunkValue(Entity)); return new ChunkIndex(chunk.X, chunk.Y); }
    }
    /// <summary>Moves the character to the specified world and starting waypoint.</summary>
    public void ChangeWorld(WorldName world, WaypointName startPoint) => Native.SetPlayerWorld(Entity, world, startPoint);
    /// <summary>Streaming radius in centimeters. G2O clamps it to 0 through 15000.</summary>
    public Distance StreamRadius
    {
        get => new(Exists(Native.GetPlayerStreamRadius(Entity)));
        set
        {
            if (value.Centimeters > 15000) throw new ArgumentOutOfRangeException(nameof(value), "G2O stream radius is limited to 15000 cm.");
            Native.SetPlayerStreamRadius(Entity, (int)MathF.Round(value.Centimeters));
        }
    }

    /// <summary>Characters streamed to this character's client.</summary>
    public IReadOnlyList<Character> StreamedCharacters => Owner.CharactersFromIds(Native.GetStreamedPlayersByPlayer(Entity));
    /// <summary>Characters currently spawned on this character's client.</summary>
    public IReadOnlyList<Character> SpawnedCharacters => Owner.CharactersFromIds(Native.GetSpawnedPlayersForPlayer(Entity));
}
