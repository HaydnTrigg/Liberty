
namespace Liberty.Game.Content;
using static Liberty.Game.Content.PatrolPaths_cpp;

public partial class SystemPatrolPath
{
    public SystemPatrolPath(StdVector<SystemPathLabel> labels, int first, int last, SystemInfo? system)
    {
        this.system = system;
        loop = false;

        path = labels[first].label;
        usage = labels[first].usage;
        mission_eligible = labels[first].mission_eligible;

        int count = 0;
        for (int label = first; label != last; ++label)
        {
            count += labels[label].indices.size();
        }

        StdVector<SystemPathLabel?> path_zones = new();
        for (int i = 1; i <= count; i++)
        {
            int zone = first;
            while (zone != last && !labels[zone].indices.contains((uint)i))
            {
                ++zone;
            }

            if (zone == last)
            {
                continue;
            }

            SystemZone? system_zone = system.find_zone(labels[zone].zone);
            system_zone.get_ends(ref labels[zone].ends.start, ref labels[zone].ends.end);
            path_zones.push_back(labels[zone]);
        }

        if (path_zones.empty())
        {
            return;
        }

        StdVector<SystemPathLabel?>.Iterator it = path_zones.begin();
        StdVector<SystemPathLabel?>.Iterator next = it + 1;
        if (next != path_zones.end())
        {
            ref readonly Vector start = ref it.Value.ends.start;
            ref readonly Vector end = ref it.Value.ends.end;
            Vector current = default;

            Vector nearest = default;
            float start_distance = GetSegmentDistance(start, next.Value.ends.start, next.Value.ends.end, ref nearest);
            float end_distance = GetSegmentDistance(end, next.Value.ends.start, next.Value.ends.end, ref nearest);
            Vector point = start_distance < end_distance ? start : end;
            if (!point.Equal(start, 1.0f))
            {
                points.push_back(start);
                current = end;
            }
            else
            {
                points.push_back(end);
                current = start;
            }

            for (++it; it != path_zones.end(); ++it)
            {
                SystemPathLabel? zone = it.Value;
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
                points.push_back(middle);
            }

            if ((points[0] - current).MagnitudeSquared() < PATH_LOOP_RANGE_SQUARED)
            {
                loop = true;
                Vector middle = (current + points[0]) * 0.5f;
                points.push_back(middle);
                points[0] = middle;
            }
            else
            {
                loop = false;
                points.push_back(current);
            }
        }
        else
        {
            loop = false;
            SystemPathLabel? only = path_zones.front();
            points.push_back(only.ends.start);
            points.push_back(only.ends.end);
        }

        uint index = 0;
        for (it = path_zones.begin(); it != path_zones.end(); ++it, ++index)
        {
            zones[it.Value.zone].push_back(index);
        }
    }

    public bool add_object(uint @object, in Vector position)
    {
        bool added = false;
        for (int i = 0; i < points.size(); i++)
        {
            if ((points[i] - position).MagnitudeSquared() < PATH_OBJECT_RANGE_SQUARED)
            {
                PatrolPathObject entry = new PatrolPathObject(@object);
                StdVector<PatrolPathObject>.Iterator it = objects.find(entry);
                if (it != objects.end())
                {
                    it.Value.points.push_back(i);
                }
                else
                {
                    entry.points.push_back(i);
                    objects.insert(entry);
                }
                added = true;
            }
        }
        return added;
    }

    public void collect(VectorSet<PatrolPathObject> targets, int min, int max, uint type)
    {
        targets.clear();

        if (min == -1)
        {
            min = 0;
        }
        if (max == -1)
        {
            max = points.size() - 1;
        }

        foreach (PatrolPathObject entry in objects)
        {
            uint object_type = unchecked((uint)-1);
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
                    targets.insert(entry);
                    break;
                }
            }
        }
    }

    public void get_object_points(uint @object, StdVector<int> indices)
    {
        indices.clear();

        StdVector<PatrolPathObject>.Iterator it = objects.find(new PatrolPathObject(@object));
        if (it != objects.end())
        {
            indices.CopyFrom(it.Value.points);
        }
    }

    public bool get_zone_segments(uint zone, StdVector<StdPair<uint, uint>> segments)
    {
        segments.clear();

        StdMap<uint, StdVector<uint>>.Iterator it = zones.find(zone);
        if (it == zones.end())
        {
            return false;
        }

        segments.reserve(it.Value.second.size() * 2);
        foreach (uint index in it.Value.second)
        {
            segments.push_back(new StdPair<uint, uint>(index, index + 1));
        }
        return true;
    }

    public int get_zones(StdVector<uint> zones)
    {
        zones.clear();
        zones.reserve(this.zones.size());
        foreach (ref readonly StdPair<uint, StdVector<uint>> entry in this.zones)
        {
            zones.push_back(entry.first);
        }
        return zones.size();
    }
}

internal static partial class PatrolPaths_cpp
{
    internal const float PATH_LOOP_RANGE_SQUARED = (float)(5000.0f * 5000.0f);
}
