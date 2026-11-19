using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Pozycja w świecie Gothic, w centymetrach.</summary>
public readonly record struct Position
{
    public float X { get; }
    public float Y { get; }
    public float Z { get; }
    public Position(float x, float y, float z)
    {
        Validate.Finite(x); Validate.Finite(y); Validate.Finite(z);
        X = x; Y = y; Z = z;
    }
    public float DistanceSquared(Position other)
    {
        float x = X - other.X, y = Y - other.Y, z = Z - other.Z;
        return x * x + y * y + z * z;
    }
    public Distance DistanceTo(Position other) => new(MathF.Sqrt(DistanceSquared(other)));
}

/// <summary>Indeks fragmentu (chunk) świata, w którym znajduje się postać.</summary>
public readonly record struct ChunkIndex(int X, int Y);
