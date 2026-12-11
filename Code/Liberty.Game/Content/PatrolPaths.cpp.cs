
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.PatrolPaths_cpp;

public partial class SystemPatrolPath
{
    public SystemPatrolPath(List<SystemPathLabel> labels, int first, int last, SystemInfo? system)
    {
        loop = false;

        usage = labels[first].usage;

        int count = 0;
        for (int label = first; label != last; ++label)
        {
            count += labels[label].indices.Count;
        }

        List<SystemPathLabel?> path_zones = new();
        for (int i = 1; i <= count; i++)
        {
            int zone = first;
            while (zone != last && !labels[zone].indices.Contains((uint)i))
            {
                ++zone;
            }

            if (zone == last)
            {
                continue;
            }

            SystemZone? system_zone = system.find_zone(labels[zone].zone);
            system_zone.get_ends(ref labels[zone].ends.start, ref labels[zone].ends.end);
            path_zones.Add(labels[zone]);
        }

        if (path_zones.Count == 0)
        {
            return;
        }

        if (path_zones.Count > 1)
        {
            SystemPathLabel first_zone = path_zones[0]!;
            SystemPathLabel second_zone = path_zones[1]!;
            ref readonly Vector start = ref first_zone.ends.start;
            ref readonly Vector end = ref first_zone.ends.end;
            Vector current = default;

            Vector nearest = default;
            float start_distance = GetSegmentDistance(start, second_zone.ends.start, second_zone.ends.end, ref nearest);
            float end_distance = GetSegmentDistance(end, second_zone.ends.start, second_zone.ends.end, ref nearest);
            Vector point = start_distance < end_distance ? start : end;
            if (!point.Equal(start, 1.0f))
            {
                points.Add(start);
                current = end;
            }
            else
            {
                points.Add(end);
                current = start;
            }

            for (int next = 1; next < path_zones.Count; next++)
            {
                SystemPathLabel? zone = path_zones[next];
                Vector middle = default;
                if ((current - zone.ends.start).MagnitudeSquared() < (current - zone.ends.end).MagnitudeSquared())
                {
                    middle = (current + zone.ends.start) / 2.0f;
                    current = zone.ends.end;
                }
                else
                {
                    middle = (current + zone.ends.end) / 2.0f;
                    current = zone.ends.start;
                }
                points.Add(middle);
            }

            if ((points[0] - current).MagnitudeSquared() < PATH_LOOP_RANGE_SQUARED)
            {
                loop = true;
                Vector middle = (current + points[0]) * 0.5f;
                points.Add(middle);
                points[0] = middle;
            }
            else
            {
                loop = false;
                points.Add(current);
            }
        }
        else
        {
            loop = false;
            SystemPathLabel? only = path_zones[0];
            points.Add(only.ends.start);
            points.Add(only.ends.end);
        }

        for (int index = 0; index < path_zones.Count; index++)
        {
            uint zone = path_zones[index]!.zone;
            if (!zones.TryGetValue(zone, out List<uint>? segments))
            {
                segments = new List<uint>();
                zones.Add(zone, segments);
            }
            segments.Add((uint)index);
        }
    }

    public void add_object(uint @object, in Vector position)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if ((points[i] - position).MagnitudeSquared() < PATH_OBJECT_RANGE_SQUARED)
            {
                PatrolPathObject entry = new PatrolPathObject(@object);
                int it = objects.IndexOf(entry);
                if (it != -1)
                {
                    objects[it].points.Add(i);
                }
                else
                {
                    entry.points.Add(i);
                    objects.AddUnique(entry);
                }
            }
        }
    }

    public void collect(VectorSet<PatrolPathObject> targets, int min, int max, ObjectType type)
    {
        targets.Clear();

        if (min == -1)
        {
            min = 0;
        }
        if (max == -1)
        {
            max = points.Count - 1;
        }

        foreach (PatrolPathObject entry in objects)
        {
            ObjectType object_type = OBJ_ALL;
            if (type != 0)
            {
                Pub.SpaceObj.GetType(entry.@object, ref object_type);
            }
            if ((object_type & type) == 0)
            {
                continue;
            }

            foreach (int point in entry.points)
            {
                bool inside = min <= max ? (min <= point && point <= max) : (min <= point || point <= max);
                if (inside)
                {
                    targets.AddUnique(entry);
                    break;
                }
            }
        }
    }

    public void get_object_points(uint @object, List<int> indices)
    {
        indices.Clear();

        int it = objects.IndexOf(new PatrolPathObject(@object));
        if (it != -1)
        {
            indices.AddRange(objects[it].points);
        }
    }

    public void get_zone_segments(uint zone, List<(uint start, uint end)> segments)
    {
        segments.Clear();

        if (!zones.TryGetValue(zone, out List<uint>? indices))
        {
            return;
        }

        foreach (uint index in indices)
        {
            segments.Add((index, index + 1));
        }
    }

    public void get_zones(List<uint> zones)
    {
        zones.Clear();
        zones.AddRange(this.zones.Keys);
    }
}

internal static partial class PatrolPaths_cpp
{
    internal const float PATH_LOOP_RANGE_SQUARED = (float)(5000.0f * 5000.0f);
}
