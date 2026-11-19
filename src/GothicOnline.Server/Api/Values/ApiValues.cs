using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

public readonly record struct EntityId
{
    public int Value { get; }
    public EntityId(int value) { ArgumentOutOfRangeException.ThrowIfNegative(value); Value = value; }
    public static implicit operator EntityId(PlayerId id) => new(id.Value);
    public static implicit operator EntityId(NpcId id) => new(id.Value);
}

public readonly record struct TimerId(int Value);

public readonly record struct GroundItemId(int Value);

public readonly record struct NpcActionId(int Value);

public readonly record struct NpcActionType(int Value);

public readonly record struct NpcActionStatus(int Value);

public readonly record struct UnixTimestamp(long Seconds);

public readonly record struct WaypointName
{
    public string Value { get; }
    public WaypointName(string value) => Value = Validate.Text(value);
}

public readonly record struct MdsName
{
    public string Value { get; }
    public MdsName(string value) => Value = Validate.Text(value);
}

public readonly record struct Scale3(float X, float Y, float Z);

public readonly record struct EulerAngles(float X, float Y, float Z);

public readonly record struct WorldTime(int Day, int Hour, int Minute);

public readonly record struct ClockTime(int Hour, int Minute);

public readonly record struct DaedalusSymbol(string Name, int Index);

public readonly record struct NpcActionInfo(NpcActionType Type, NpcActionId Id, NpcActionStatus Status);

public readonly record struct NpcActionEntry(NpcActionType Type, NpcActionId Id);

public readonly record struct FaceAnimation(AnimationName AniName, int Layer);

public readonly record struct WaypointInfo(WaypointName Name, Position Position);

/// <summary>Fields of a native Vec3, read inside the module (no handle, nothing to dispose).</summary>
public readonly record struct Vec3Value(float X, float Y, float Z);

/// <summary>Fields of a native Vec2i, read inside the module.</summary>
public readonly record struct Vec2iValue(int X, int Y);

/// <summary>Fields of a native Color, read inside the module.</summary>
public readonly record struct ColorValue(int R, int G, int B, int A);

public sealed record PlayerVisual(string BodyModel, int BodyTxt, string HeadModel, int HeadTxt, int TeethTxt, int SkinColor);

public sealed record BanInfo(string? Serial = null, string? Mac = null, string? Ip = null, string? Name = null,
    string? Reason = null, UnixTimestamp? Timestamp = null, ScriptTable? Meta = null) : IDisposable
{
    public void Dispose() => Meta?.Dispose();
}

public sealed record GroundItemOptions(ItemInstance Instance, int Amount = 1, bool PhysicsEnabled = false,
    Position Position = default, EulerAngles Rotation = default, WorldName? World = null, VirtualWorldId VirtualWorld = default);
