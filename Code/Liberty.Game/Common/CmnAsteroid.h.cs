using System.Collections.Generic;

namespace Liberty.Game.Common;

public static partial class CmnAsteroid
{
    public enum CubeState
    {
        CUBE_UNVISITED = 0,
        CUBE_CREATED = 1,
        CUBE_ALIVE = 2,
        CUBE_EXPIRED = 3,
    }

    public partial class AxisRotations
    {
        public AxisRotations()
        {
            x[1] = y[1] = z[1] = 1.5707964f;
            x[2] = y[2] = z[2] = 3.1415927f;
            x[0] = y[0] = z[0] = 0.0f;
            x[3] = y[3] = z[3] = 4.712389f;
        }

        public float[] x = new float[4];
        public float[] y = new float[4];
        public float[] z = new float[4];
    }

    public partial class CubeAsteroid
    {
        public CubeAsteroid()
        {
            pos.X = 0.0f;
            pos.Y = 0.0f;
            pos.Z = 0.0f;
            arch = null;
            mine = false;
            orient = Matrix3.Identity;
            instantKill = false;
        }

        protected virtual void Destruct()
        {
            if (arch != null)
            {
                arch.Release();
            }
        }

        public void Delete() => Destruct();

        public Archetype.Asteroid? arch;
        public Vector pos;
        public Matrix3 orient;
        public bool mine;
        public bool instantKill;
    }

    public partial class AsteroidCubeArch
    {
        protected virtual void Destruct()
        {
            foreach (CmnAsteroid.CubeAsteroid asteroid in asteroids)
            {
                asteroid.Delete();
            }
            asteroids.Clear();
        }

        public void Delete() => Destruct();

        public CmnAsteroid.CubeAsteroid add_asteroid()
        {
            CmnAsteroid.CubeAsteroid asteroid = new();
            asteroids.Add(asteroid);
            return asteroid;
        }

        public List<CmnAsteroid.CubeAsteroid> asteroids = [];
        public int cubeSize;
    }

    public partial class asteroid_marker
    {
        public asteroid_marker()
        {
            cube = 0;
            id = 0;
            @object = 0;
            next = null;
            active = false;
            mine = false;
            instantKill = false;
        }

        protected virtual void Destruct()
        {
            if (next != null)
            {
                next.Delete();
            }
        }

        public void Delete() => Destruct();

        public uint cube;
        public uint id;
        public uint @object;
        public bool active;
        public bool mine;
        public bool instantKill;
        public CmnAsteroid.asteroid_marker? next;
    }

    public partial class LootableZone
    {
        public LootableZone()
        {
            dynamicLootCountMin = 1;
            dynamicLootCountMax = 1;
            dynamicLootDifficulty = 1;
        }

        public ID_String dynamicLootContainer = new();
        public ID_String dynamicLootCommodity = new();
        public int dynamicLootCountMin;
        public int dynamicLootCountMax;
        public int dynamicLootDifficulty;
    }

    public partial class CAsteroidCube
    {
        public void set_system(uint cube_system)
        {
            system = cube_system;
        }

        public float time;
        public CmnAsteroid.CAsteroidField? field;
        public uint id;
        public Matrix3 orient;
        public CmnAsteroid.CubeState state;
        public List<CAsteroid> asteroids = [];
        public uint system;
        public bool empty;
    }

    public partial class CAsteroidField
    {
        public CmnAsteroid.AxisRotations get_axis_rotations()
        {
            return rotations;
        }

        public int get_cube_size()
        {
            return cubeSize;
        }

        public Exclusion.AsteroidExclusionZoneMgr? get_exclusion_mgr()
        {
            return exclusionMgr;
        }

        public void set_cube_size(int cube_size)
        {
            cubeSize = cube_size;
            cubeArch.cubeSize = cube_size;
        }

        public void set_fill_dist(int distance)
        {
            fillDist = distance;
        }

        public void set_empty_freq(float frequency)
        {
            emptyFreq = frequency;
        }

        public void set_system(uint field_system)
        {
            system = field_system;
        }

        public void set_zone(Universe.IZone? field_zone)
        {
            zone = field_zone;
        }

        public CmnAsteroid.AsteroidCubeArch cubeArch = new();
        public int refCount;
        public SortedDictionary<uint, CmnAsteroid.CAsteroidCube> cubes = [];
        public Universe.IZone? zone;
        public CmnAsteroid.asteroid_marker? changes;
        public Exclusion.AsteroidExclusionZoneMgr? exclusionMgr;
        public List<Universe.IZone> lootZones = [];
        public uint system;
        public int cubeSize;
        public int fillDist;
        public float emptyFreq;
        public CmnAsteroid.AxisRotations rotations = new();
    }

    public partial class CAsteroidSystem
    {
        public void set_sys_id(uint id)
        {
            system = id;
        }

        public int refCount;
        public uint system;
        public List<CmnAsteroid.CAsteroidField> fields = [];
        public int findIndex;
    }

    public static int closest_cube_coord(int coord, int cube_size, int half_size)
    {
        if (coord > 0)
        {
            return coord / cube_size * cube_size + half_size;
        }
        return coord / cube_size * cube_size - half_size;
    }
}
