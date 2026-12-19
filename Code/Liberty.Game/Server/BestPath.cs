using System.Collections.Generic;

namespace Liberty.Game.Server;

public class BestPath
{
    public uint Id = 0;
    public bool Failed = false;
    public List<BestPathWaypoint> Waypoints = new();

    public void CopyFrom(BestPath other)
    {
        Id = other.Id;
        Failed = other.Failed;
        Waypoints.Clear();
        Waypoints.AddRange(other.Waypoints);
    }
}
