using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

/// <summary>Item instance name from Gothic.dat, such as ITMW_SCHWERT1.</summary>
public readonly record struct ItemInstance
{
    private readonly string? value;
    public string Value => value ?? throw new InvalidOperationException("ItemInstance must be initialized.");
    public ItemInstance(string value) => this.value = Validate.Identifier(value);
    public override string ToString() => Value;
}

/// <summary>Character instance name from Gothic.dat, such as PC_HERO or WOLF.</summary>
public readonly record struct NpcInstance
{
    private readonly string? value;
    public string Value => value ?? throw new InvalidOperationException("NpcInstance must be initialized.");
    public NpcInstance(string value) => this.value = Validate.Identifier(value);
    public static NpcInstance Hero => new("PC_HERO");
    public override string ToString() => Value;
}

public readonly record struct AnimationName
{
    private readonly string? value;
    public string Value => value ?? throw new InvalidOperationException("AnimationName must be initialized.");
    public AnimationName(string value) => this.value = Validate.Identifier(value);
    public override string ToString() => Value;
}

public readonly record struct WorldName
{
    private readonly string? value;
    public string Value => value ?? throw new InvalidOperationException("WorldName must be initialized.");
    public WorldName(string value) => this.value = Validate.Text(value).Replace('/', '\\').ToUpperInvariant();
    public static WorldName NewWorld => new("NEWWORLD\\NEWWORLD.ZEN");
    public override string ToString() => Value;
}
