using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class SystemPatrolPath
{
    public VectorSet<PatrolPathObject> Objects = new();
    public List<Vector> Points = new();
    public SortedDictionary<uint, List<uint>> Zones = new();
    public bool Loop;
    public PathUsage Usage;

    public SystemPatrolPath(List<SystemPathLabel> labels, int first, int last, SystemInfo? system)
    {
        Loop = false;

        Usage = labels[first].Usage;

        int count = 0;
        for (int labelIndex = first; labelIndex != last; ++labelIndex)
        {
            count += labels[labelIndex].Indices.Count;
        }

        List<SystemPathLabel?> pathZones = new();
        for (int pathIndex = 1; pathIndex <= count; pathIndex++)
        {
            int labelIndex = first;
            while (labelIndex != last && !labels[labelIndex].Indices.Contains((uint)pathIndex))
            {
                ++labelIndex;
            }

            if (labelIndex == last)
            {
                continue;
            }

            SystemZone? systemZone = system.FindZone(labels[labelIndex].Zone);
            systemZone.GetEnds(ref labels[labelIndex].AxisEnds.Start, ref labels[labelIndex].AxisEnds.End);
            pathZones.Add(labels[labelIndex]);
        }

        if (pathZones.Count == 0)
        {
            return;
        }

        if (pathZones.Count > 1)
        {
            SystemPathLabel firstZone = pathZones[0]!;
            SystemPathLabel secondZone = pathZones[1]!;
            ref readonly Vector start = ref firstZone.AxisEnds.Start;
            ref readonly Vector end = ref firstZone.AxisEnds.End;
            Vector current = default;

            Vector nearest = default;
            float startDistance = SpawnPlaces.GetSegmentDistance(start, secondZone.AxisEnds.Start, secondZone.AxisEnds.End, ref nearest);
            float endDistance = SpawnPlaces.GetSegmentDistance(end, secondZone.AxisEnds.Start, secondZone.AxisEnds.End, ref nearest);
            Vector innerEnd = startDistance < endDistance ? start : end;
            if (!innerEnd.Equal(start, 1.0f))
            {
                Points.Add(start);
                current = end;
            }
            else
            {
                Points.Add(end);
                current = start;
            }

            for (int zoneIndex = 1; zoneIndex < pathZones.Count; zoneIndex++)
            {
                SystemPathLabel? zone = pathZones[zoneIndex];
                Vector middle = default;
                if ((current - zone.AxisEnds.Start).MagnitudeSquared() < (current - zone.AxisEnds.End).MagnitudeSquared())
                {
                    middle = (current + zone.AxisEnds.Start) / 2.0f;
                    current = zone.AxisEnds.End;
                }
                else
                {
                    middle = (current + zone.AxisEnds.End) / 2.0f;
                    current = zone.AxisEnds.Start;
                }
                Points.Add(middle);
            }

            if ((Points[0] - current).MagnitudeSquared() < PathLoopRangeSquared)
            {
                Loop = true;
                Vector middle = (current + Points[0]) * 0.5f;
                Points.Add(middle);
                Points[0] = middle;
            }
            else
            {
                Loop = false;
                Points.Add(current);
            }
        }
        else
        {
            Loop = false;
            SystemPathLabel? onlyZone = pathZones[0];
            Points.Add(onlyZone.AxisEnds.Start);
            Points.Add(onlyZone.AxisEnds.End);
        }

        for (int index = 0; index < pathZones.Count; index++)
        {
            uint zone = pathZones[index]!.Zone;
            if (!Zones.TryGetValue(zone, out List<uint>? segments))
            {
                segments = new List<uint>();
                Zones.Add(zone, segments);
            }
            segments.Add((uint)index);
        }
    }

    public void AddObject(uint @object, in Vector position)
    {
        for (int pointIndex = 0; pointIndex < Points.Count; pointIndex++)
        {
            if ((Points[pointIndex] - position).MagnitudeSquared() < PatrolPathObject.PathObjectRangeSquared)
            {
                PatrolPathObject entry = new PatrolPathObject(@object);
                int index = Objects.IndexOf(entry);
                if (index != -1)
                {
                    Objects[index].Points.Add(pointIndex);
                }
                else
                {
                    entry.Points.Add(pointIndex);
                    Objects.AddUnique(entry);
                }
            }
        }
    }

    public void Collect(VectorSet<PatrolPathObject> targets, int firstPoint, int lastPoint, ObjectType type)
    {
        targets.Clear();

        if (firstPoint == -1)
        {
            firstPoint = 0;
        }
        if (lastPoint == -1)
        {
            lastPoint = Points.Count - 1;
        }

        foreach (PatrolPathObject entry in Objects)
        {
            ObjectType objectType = ObjectType.All;
            if (type != 0)
            {
                SpaceObjects.GetType(entry.Object, ref objectType);
            }
            if ((objectType & type) == 0)
            {
                continue;
            }

            foreach (int point in entry.Points)
            {
                bool inside = firstPoint <= lastPoint ? (firstPoint <= point && point <= lastPoint) : (firstPoint <= point || point <= lastPoint);
                if (inside)
                {
                    targets.AddUnique(entry);
                    break;
                }
            }
        }
    }

    public void GetObjectPoints(uint @object, List<int> indices)
    {
        indices.Clear();

        int index = Objects.IndexOf(new PatrolPathObject(@object));
        if (index != -1)
        {
            indices.AddRange(Objects[index].Points);
        }
    }

    public void GetZoneSegments(uint zone, List<(uint start, uint end)> segments)
    {
        segments.Clear();

        if (!Zones.TryGetValue(zone, out List<uint>? indices))
        {
            return;
        }

        foreach (uint index in indices)
        {
            segments.Add((index, index + 1));
        }
    }

    public void GetZones(List<uint> zones)
    {
        zones.Clear();
        zones.AddRange(this.Zones.Keys);
    }

    private const float PathLoopRangeSquared = (float)(5000.0f * 5000.0f);
}
