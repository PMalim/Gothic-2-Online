using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

/// <summary>Id gracza. Brak niejawnej konwersji do id NPC ani int.</summary>
public readonly record struct PlayerId
{
    public int Value { get; }
    public PlayerId(int value) { ArgumentOutOfRangeException.ThrowIfNegative(value); Value = value; }
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Id NPC. Nie identyfikuje generacji obiektu; do przechowywania używaj Npc.</summary>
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
