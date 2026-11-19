using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

/// <summary>Kąt na osi Y, w stopniach, normalizowany do [0, 360).</summary>
public readonly record struct Angle
{
    public float Degrees { get; }
    public Angle(float degrees) { Validate.Finite(degrees); Degrees = (degrees % 360 + 360) % 360; }
}

/// <summary>Nieujemna odległość. Gothic używa centymetrów; konwersja z metrów jest jawna.</summary>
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

/// <summary>Czas świata gry z dokładnością do minuty.</summary>
public readonly record struct GameTime
{
    public int Hour { get; }
    public int Minute { get; }
    public GameTime(int hour, int minute) { Validate.Range(hour, 0, 23); Validate.Range(minute, 0, 59); Hour = hour; Minute = minute; }
    public override string ToString() => $"{Hour:D2}:{Minute:D2}";
}

/// <summary>Kolor RGB. Składowe byte mają zakres 0–255.</summary>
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

/// <summary>Procent umiejętności broni, od 0 do 100.</summary>
public readonly record struct Proficiency
{
    public int Percent { get; }
    public Proficiency(int percent) { Validate.Range(percent, 0, 100); Percent = percent; }
}
