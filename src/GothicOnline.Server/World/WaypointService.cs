using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Waypointy świata ZEN.</summary>
public sealed class WaypointService
{
    private readonly Server server;
    internal WaypointService(Server server) => this.server = server;
    private ServerApi Native { get { server.CheckThread(); return server.Api.Server; } }
    public Position GetPosition(WorldName world, WaypointName waypoint) => Character.ToPosition(Native.GetWaypointValue(world, waypoint));
    /// <summary>Najbliższy waypoint. searchRadius ogranicza przeszukiwanie do siatki wokół punktu; null przeszukuje cały świat.</summary>
    public WaypointInfo FindNearest(WorldName world, Position position, Distance? searchRadius = null) =>
        Native.GetNearestWaypoint(world, (int)MathF.Round(position.X), (int)MathF.Round(position.Y), (int)MathF.Round(position.Z),
            searchRadius is { } radius ? radius.Centimeters : -1f);
    /// <summary>Najkrótsza ścieżka między waypointami (klasa Way), od start do end.</summary>
    public IReadOnlyList<WaypointName> FindPath(WorldName world, WaypointName start, WaypointName end)
    {
        server.CheckThread();
        using var way = new Way(server, world, start, end);
        return way.GetWaypoints();
    }
}
