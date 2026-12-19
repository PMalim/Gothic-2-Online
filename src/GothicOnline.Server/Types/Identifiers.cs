using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

/// <summary>Identifier for a player slot, distinct from an NPC identifier.</summary>
public readonly record struct PlayerId
{
    public int Value { get; }
    public PlayerId(int value) { ArgumentOutOfRangeException.ThrowIfNegative(value); Value = value; }
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Identifier for an NPC slot. Retain the NPC wrapper to track a specific entity lifetime.</summary>
public readonly record struct NpcId
{
    public int Value { get; }
    public NpcId(int value) { ArgumentOutOfRangeException.ThrowIfNegative(value); Value = value; }
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

public readonly record struct VirtualWorldId
{
    public int Value { get; }
    public VirtualWorldId(int value) { ArgumentOutOfRangeException.ThrowIfNegative(value); Value = value; }
    public static VirtualWorldId Default => new(0);
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
