using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

/// <summary>Yaw in degrees, normalized to the range [0, 360).</summary>
public readonly record struct Angle
{
    public float Degrees { get; }
    public Angle(float degrees) { Validate.Finite(degrees); Degrees = (degrees % 360 + 360) % 360; }
}

/// <summary>Nonnegative distance in Gothic centimeters. Convert explicitly from meters when needed.</summary>
public readonly record struct Distance : IComparable<Distance>
{
    public float Centimeters { get; }
    public Distance(float centimeters)
    {
        Validate.Finite(centimeters);
        ArgumentOutOfRangeException.ThrowIfNegative(centimeters);
        Centimeters = centimeters;
    }
    public static Distance FromMeters(float meters) => new(meters * 100);
    public int CompareTo(Distance other) => Centimeters.CompareTo(other.Centimeters);
    public static bool operator <(Distance a, Distance b) => a.CompareTo(b) < 0;
    public static bool operator >(Distance a, Distance b) => a.CompareTo(b) > 0;
    public static bool operator <=(Distance a, Distance b) => a.CompareTo(b) <= 0;
    public static bool operator >=(Distance a, Distance b) => a.CompareTo(b) >= 0;
}

/// <summary>Time of day in the game world, to the nearest minute.</summary>
public readonly record struct GameTime
{
    public int Hour { get; }
    public int Minute { get; }
    public GameTime(int hour, int minute) { Validate.Range(hour, 0, 23); Validate.Range(minute, 0, 59); Hour = hour; Minute = minute; }
    public override string ToString() => $"{Hour:D2}:{Minute:D2}";
}

/// <summary>RGB color with components from 0 through 255.</summary>
public readonly record struct ColorRgb(byte R, byte G, byte B)
{
    public static ColorRgb White => new(255, 255, 255);
    public static ColorRgb Gold => new(255, 220, 120);
    public static ColorRgb Green => new(120, 255, 120);
    public static ColorRgb FromRgb(int r, int g, int b)
    {
        Validate.Range(r, 0, 255); Validate.Range(g, 0, 255); Validate.Range(b, 0, 255);
        return new((byte)r, (byte)g, (byte)b);
    }
}

/// <summary>Weapon proficiency from 0 to 100 percent.</summary>
public readonly record struct Proficiency
{
    public int Percent { get; }
    public Proficiency(int percent) { Validate.Range(percent, 0, 100); Percent = percent; }
}
