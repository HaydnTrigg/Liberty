
namespace Liberty.Game.Common;

public static partial class Exclusion
{
    public enum ExcludeObjectType
    {
    }

    public partial class AsteroidExclusionZone
    {
        public Universe.IZone? zone;
        public float distance;
        public bool excludeBillboards;
        public bool excludeDynamicAsteroids;
        public float emptyCubeFrequency;
        public float billboardCount;
    }

    public abstract partial class ExclusionZoneMgr
    {
        public abstract void push_back(Universe.IZone? zone, Universe.IZone? field_zone);

        public abstract bool is_excluded(in Vector position, Exclusion.ExcludeObjectType type, ref float data);

        public abstract void sort(object? data);
    }

    public partial class AsteroidExclusionZoneMgr : Exclusion.ExclusionZoneMgr
    {
        public void set_max_cliasteroid_exclusion_distance(float distance)
        {
            maxCliAsteroidDistanceSquared = distance * distance;
        }

        public void set_max_dynamicasteroid_exclusion_distance(float distance)
        {
            maxDynamicAsteroidDistanceSquared = distance * distance;
        }

        public StdVector<Exclusion.AsteroidExclusionZone?> zones = new();
        public float maxCliAsteroidDistanceSquared;
        public float maxDynamicAsteroidDistanceSquared;
    }

    public partial class NebulaExclusionZone
    {
        public ID_String get_zone_shell_name()
        {
            return zoneShellName;
        }

        public Universe.IZone? zone;
        public float distance;
        public float fogFar;
        public ID_String zoneShellName = new();
    }

    public partial class NebulaExclusionZoneMgr : Exclusion.ExclusionZoneMgr
    {
        public void set_max_distance(float distance)
        {
            maxDistanceSquared = distance * distance;
        }

        public StdVector<Exclusion.NebulaExclusionZone?> zones = new();
        public float maxDistanceSquared;
    }
}
