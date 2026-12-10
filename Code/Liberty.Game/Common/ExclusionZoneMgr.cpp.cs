
namespace Liberty.Game.Common;
using static Liberty.Game.Common.ExclusionZoneMgr_cpp;

public static partial class Exclusion
{
    public partial class AsteroidExclusionZoneMgr
    {
        public AsteroidExclusionZoneMgr()
        {
            maxCliAsteroidDistanceSquared = 4000000.0f;
            maxDynamicAsteroidDistanceSquared = 250000.0f;
        }

        protected virtual void Destruct()
        {
            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                zone?.Delete();
            }
            zones.clear();
        }

        public void Delete() => Destruct();

        public override void push_back(Universe.IZone? zone, Universe.IZone? field_zone)
        {
            zones.push_back(new Exclusion.AsteroidExclusionZone());
            zones.back()!.set_zone(zone, field_zone);
        }

        public Exclusion.AsteroidExclusionZone? back()
        {
            return zones.back();
        }

        public override bool is_excluded(in Vector position, Exclusion.ExcludeObjectType type, ref float data)
        {
            switch ((int)type)
            {
                case 0:
                    return is_cliasteroid_excluded(position, ref data);
                case 1:
                    return is_cmnasteroid_excluded(position, ref data);
                case 2:
                    return is_billboard_excluded(position, ref data);
                case 3:
                    return is_dynamic_asteroid_excluded(position);
            }
            return false;
        }

        public override void sort(object? data)
        {
            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                zone!.update_dist((Vector)data!);
            }
            Std.sort<Exclusion.AsteroidExclusionZone?>(zones.begin(), zones.end(), nearer);
        }

        private bool is_cliasteroid_excluded(in Vector position, ref float density)
        {
            density = -1.0f;

            bool excluded = false;
            for (StdVector<Exclusion.AsteroidExclusionZone?>.Iterator it = zones.begin(); !excluded && it != zones.end(); ++it)
            {
                if (it.Value!.distance > maxCliAsteroidDistanceSquared)
                {
                    break;
                }
                excluded = it.Value.zone!.get_immersion(position) != 0.0f;
                if (excluded && it.Value.emptyCubeFrequency >= 0.0f)
                {
                    density = it.Value.emptyCubeFrequency;
                    excluded = false;
                }
            }
            return excluded;
        }

        private bool is_cmnasteroid_excluded(in Vector position, ref float density)
        {
            density = -1.0f;

            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                if (zone!.zone!.get_immersion(position) != 0.0f)
                {
                    if (zone.emptyCubeFrequency < 0.0f)
                    {
                        return true;
                    }
                    density = zone.emptyCubeFrequency;
                }
            }
            return false;
        }

        private bool is_billboard_excluded(in Vector position, ref float count)
        {
            bool found = false;

            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                if (zone!.excludeBillboards)
                {
                    if (zone.zone!.get_immersion(position) != 0.0f)
                    {
                        return true;
                    }
                }
                else
                {
                    float billboards = zone.billboardCount;
                    if (!found && billboards > 0.0f && zone.zone!.get_immersion(position) != 0.0f)
                    {
                        found = true;
                        count = billboards;
                    }
                }
            }
            return false;
        }

        private bool is_dynamic_asteroid_excluded(in Vector position)
        {
            bool excluded = false;

            for (StdVector<Exclusion.AsteroidExclusionZone?>.Iterator it = zones.begin(); !excluded && it != zones.end(); ++it)
            {
                Exclusion.AsteroidExclusionZone? zone = it.Value;
                if (zone!.distance > maxDynamicAsteroidDistanceSquared)
                {
                    break;
                }
                if (zone.excludeDynamicAsteroids)
                {
                    excluded = zone.zone!.get_immersion(position) != 0.0f;
                }
            }
            return excluded;
        }

        public int get_max_billboard_count()
        {
            int max = -1;

            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                int count = FloatToInt(zone!.billboardCount);
                if (count > 0.0f && count > max)
                {
                    max = count;
                }
            }
            return max;
        }

        public void normalize_billboard_density(int total)
        {
            float scale = 1.0f / total;

            foreach (Exclusion.AsteroidExclusionZone? zone in zones)
            {
                int count = FloatToInt(zone!.billboardCount);
                if (count > 0.0f)
                {
                    zone.billboardCount = count * scale;
                }
            }
        }
    }
}

public static partial class Exclusion
{
    public partial class AsteroidExclusionZone
    {
        public AsteroidExclusionZone()
        {
            zone = null;
            distance = 10000000.0f;
            excludeBillboards = false;
            excludeDynamicAsteroids = false;
            emptyCubeFrequency = -1.0f;
            billboardCount = -1.0f;
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public Universe.IZone? get_zone()
        {
            return zone;
        }

        public void update_dist(in Vector position)
        {
            if (zone == null)
            {
                return;
            }

            Vector offset = position - zone.get_position();
            float length;
            float edge;
            switch ((int)zone.get_shape())
            {
                case ZONE_SPHERE:
                    length = offset.Magnitude();
                    edge = zone.get_radius();
                    break;

                case ZONE_ELLIPSOID:
                    length = offset.Magnitude();
                    offset /= length;
                    edge = zone.get_edge_distance(offset);
                    break;

                default:
                    distance = 0.0f;
                    return;
            }

            distance = length - edge;
            if (distance < 0.0f)
            {
                distance = 0.0f;
            }
            else
            {
                distance *= distance;
            }
        }

        public bool set_zone(Universe.IZone? new_zone, Universe.IZone? field_zone)
        {
            zone = new_zone;
            if (zone != null)
            {
                return field_zone!.get_immersion(zone.get_position()) > 0.0;
            }
            return false;
        }
    }
}

public static partial class Exclusion
{
    public partial class NebulaExclusionZoneMgr
    {
        public NebulaExclusionZoneMgr()
        {
        }

        protected virtual void Destruct()
        {
            foreach (Exclusion.NebulaExclusionZone? zone in zones)
            {
                zone?.Delete();
            }
            zones.clear();
        }

        public void Delete() => Destruct();

        public Exclusion.NebulaExclusionZone? back()
        {
            return zones.back();
        }

        public override void push_back(Universe.IZone? zone, Universe.IZone? nebula_zone)
        {
            zones.push_back(new Exclusion.NebulaExclusionZone());

            bool inside = back()!.set_zone(zone, nebula_zone);
            if (zone!.get_edge_fraction() <= 0.0f)
            {
                COMMON_ERROR("Common/ExclusionZoneMgr.cpp", 307, "DATA ERROR: edge fraction must be added to exclusion zone %u inorder for transitions to work", zone.get_id());
            }
            if (!inside)
            {
                COMMON_ERROR("Common/ExclusionZoneMgr.cpp", 311, "DATA ERROR: exclusion zone %u not inside nebula", zone.get_id());
            }
        }

        public override bool is_excluded(in Vector position, Exclusion.ExcludeObjectType type, ref float arg2)
        {
            if ((int)type != 4)
            {
                return false;
            }

            foreach (Exclusion.NebulaExclusionZone? zone in zones)
            {
                if (zone!.zone!.get_immersion(position) != 0.0f)
                {
                    return true;
                }
            }
            return false;
        }

        public override void sort(object? data)
        {
            foreach (Exclusion.NebulaExclusionZone? zone in zones)
            {
                zone!.update_dist((Vector)data!);
            }
            Std.sort<Exclusion.NebulaExclusionZone?>(zones.begin(), zones.end(), nearer);
        }

        public bool is_in_exclusion_zone(in Vector position, ref Exclusion.NebulaExclusionZone? found, ref float immersion, bool check_distance)
        {
            found = null;
            immersion = 0.0f;
            foreach (Exclusion.NebulaExclusionZone? zone in zones)
            {
                if (check_distance && zone!.distance > 10.0f)
                {
                    break;
                }

                float value = zone!.zone!.get_immersion(position);
                if (value > 1e-5f)
                {
                    found = zone;
                    immersion = value;
                    return true;
                }
            }
            return false;
        }
    }
}

public static partial class Exclusion
{
    public partial class NebulaExclusionZone
    {
        public NebulaExclusionZone()
        {
            zone = null;
            distance = 10000000.0f;
            fogFar = -1.0f;
            zoneShellName.clear();
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public Universe.IZone? get_zone()
        {
            return zone;
        }

        public float get_fog_far()
        {
            return fogFar;
        }

        public void set_fog_far(float fog_far)
        {
            fogFar = fog_far;
        }

        public void update_dist(in Vector position)
        {
            if (zone != null)
            {
                distance = (position - zone.get_position()).Magnitude() - zone.get_radius();
                if (distance < 0.0f)
                {
                    distance = 0.0f;
                }
                else
                {
                    distance *= distance;
                }
            }
        }

        public bool set_zone(Universe.IZone? new_zone, Universe.IZone? nebula_zone)
        {
            zone = new_zone;

            if ((int)new_zone!.get_shape() != ZONE_SPHERE)
            {
                COMMON_ERROR("Common/ExclusionZoneMgr.cpp", 419, "DATA ERROR: nebula exclusion zones may only be SPHERE shaped\n %u is not a sphere zone", new_zone.get_id());
            }

            float immersion = nebula_zone!.get_immersion(zone!.get_position());
            if (!(immersion >= 1.0f))
            {
                COMMON_ERROR("Common/ExclusionZoneMgr.cpp", 427, "DATA ERROR: nebula exclusion zone (%u) is not fully inside nebula zone (%u)\n", new_zone.get_id(),
                    nebula_zone.get_id());
            }
            return immersion > 0.0f;
        }

        public void set_zone_shell_name(string? name)
        {
            zoneShellName = new ID_String(name);
        }
    }
}

internal static partial class ExclusionZoneMgr_cpp
{
    internal const int ZONE_SPHERE = 1;
    internal const int ZONE_ELLIPSOID = 2;

    internal static bool nearer(Exclusion.AsteroidExclusionZone? a, Exclusion.AsteroidExclusionZone? b)
    {
        return a!.distance < b!.distance;
    }

    internal static bool nearer(Exclusion.NebulaExclusionZone? a, Exclusion.NebulaExclusionZone? b)
    {
        return a!.distance < b!.distance;
    }
}
