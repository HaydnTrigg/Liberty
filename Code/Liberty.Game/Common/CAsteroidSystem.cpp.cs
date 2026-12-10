
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CAsteroidSystem_cpp;

public static partial class CmnAsteroid
{
    public static int Load(uint system)
    {
        StdMap<uint, CmnAsteroid.CAsteroidSystem>.Iterator it = asteroid_systems.find(system);
        if (it != asteroid_systems.end())
        {
            it.Value.second.AddRef();
            return 2;
        }
        CmnAsteroid.CAsteroidSystem added = asteroid_systems.try_emplace(system).first.Value.second;
        added.AddRef();
        added.set_sys_id(system);
        return 1;
    }

    public static int Unload(uint system)
    {
        StdMap<uint, CmnAsteroid.CAsteroidSystem>.Iterator it = asteroid_systems.find(system);
        if (it == asteroid_systems.end())
        {
            return 0;
        }
        if (it.Value.second.Release() == 0)
        {
            it.Value.second.Delete();
            asteroid_systems.erase(it);
            return 1;
        }
        return 2;
    }

    public static void Update(IObjDB? database, float delta)
    {
        StdMap<uint, CmnAsteroid.CAsteroidSystem>.Iterator it = asteroid_systems.find(database!.get_system()!.get_id());
        if (it != asteroid_systems.end())
        {
            it.Value.second.update(database, delta);
        }
    }

    public static CmnAsteroid.CAsteroidField? CreateAsteroidField(uint system)
    {
        StdMap<uint, CmnAsteroid.CAsteroidSystem>.Iterator it = asteroid_systems.find(system);
        if (it != asteroid_systems.end())
        {
            return it.Value.second.create_field();
        }
        Load(system);
        return null;
    }

    public static CmnAsteroid.CAsteroidSystem? Find(uint system)
    {
        StdMap<uint, CmnAsteroid.CAsteroidSystem>.Iterator it = asteroid_systems.find(system);
        return it != asteroid_systems.end() ? it.Value.second : null;
    }

    public static bool compute_cube_orientation(uint cube_id, ref Matrix3 orientation, CmnAsteroid.AxisRotations rotations, float empty_freq)
    {
        cube_random.set_seed(cube_id);
        for (int skip = cube_random.rand() >> 13; skip > 0; skip--)
        {
            cube_random.rand();
        }
        if (empty_freq >= 0.0f && cube_random.rand() / 32768.0f < empty_freq)
        {
            return false;
        }

        int x = FloatToInt(cube_random.rand() / 8192.0f);
        int y = FloatToInt(cube_random.rand() / 8192.0f);
        int z = FloatToInt(cube_random.rand() / 8192.0f);

        float angle = rotations.x[clamp_rotation(x)];
        float c = global::System.MathF.Cos(angle);
        float s = global::System.MathF.Sin(angle);
        for (int i = 0; i < 3; i++)
        {
            float t = orientation[1, i];
            orientation[1, i] = c * t - s * orientation[2, i];
            orientation[2, i] = c * orientation[2, i] + t * s;
        }

        angle = rotations.y[clamp_rotation(y)];
        c = global::System.MathF.Cos(angle);
        s = global::System.MathF.Sin(angle);
        for (int i = 0; i < 3; i++)
        {
            float t = orientation[0, i];
            orientation[0, i] = c * t + s * orientation[2, i];
            orientation[2, i] = c * orientation[2, i] - t * s;
        }

        angle = rotations.z[clamp_rotation(z)];
        c = global::System.MathF.Cos(angle);
        s = global::System.MathF.Sin(angle);
        for (int i = 0; i < 3; i++)
        {
            float t = orientation[0, i];
            orientation[0, i] = c * t - s * orientation[1, i];
            orientation[1, i] = c * orientation[1, i] + t * s;
        }
        return true;
    }

    public static uint compute_cube_id(in Vector position)
    {
        int x = round_coord(position.X);
        int y = round_coord(position.Y);
        int z = round_coord(position.Z);
        uint cx = (uint)((x < 0 ? -x : x) >> 7);
        uint cy = (uint)((y < 0 ? -y : y) >> 7);
        uint cz = (uint)((z < 0 ? -z : z) >> 7);
        if (cx > 0x3FF || cy > 0x1FF || cz > 0x3FF)
        {
            return 0;
        }
        if (x < 0)
        {
            cx |= 0x400;
        }
        if (z < 0)
        {
            cz |= 0x400;
        }
        if (y < 0)
        {
            cy |= 0x200;
        }
        return (cx << 21) | (cz << 10) | cy;
    }
}

public static partial class CmnAsteroid
{
    public partial class CAsteroidSystem
    {
        public CAsteroidSystem()
        {
            system = 0;
            refCount = 0;
        }

        protected virtual void Destruct()
        {
            system = 0;
            foreach (CmnAsteroid.CAsteroidField? field in fields)
            {
                field!.Release();
            }
            fields.clear();
        }

        public void Delete() => Destruct();

        public CmnAsteroid.CAsteroidField? create_field()
        {
            fields.push_back(new CmnAsteroid.CAsteroidField());
            CmnAsteroid.CAsteroidField field = fields.back()!;
            field.AddRef();
            field.set_system(system);
            return field;
        }

        public void update(IObjDB? database, float delta)
        {
            foreach (CmnAsteroid.CAsteroidField? field in fields)
            {
                field!.flush_changes();
            }

            IObjDB.Iterator objects = new();
            objects.list = null;
            objects.node = null;
            objects.types = POPULATING_OBJECT_TYPES;
            IObjRW? @object;
            while ((@object = database!.traverse(objects)) != null)
            {
                bool in_lane = false;
                @object.is_using_tradelane(ref in_lane);
                if (in_lane)
                {
                    continue;
                }
                Vector position = @object.get_position();
                Vector direction = -@object.get_orientation().GetK();
                int count = 0;
                foreach (CmnAsteroid.CAsteroidField? field in fields)
                {
                    if (field!.near_field(position))
                    {
                        count++;
                        field.populate_asteroids(position, direction);
                        if (count >= 2)
                        {
                            break;
                        }
                    }
                }
            }

            foreach (CmnAsteroid.CAsteroidField? field in fields)
            {
                field!.update(delta);
            }
        }

        public int AddRef()
        {
            return ++refCount;
        }

        public int Release()
        {
            return --refCount;
        }

        public CmnAsteroid.CAsteroidField? FindFirst()
        {
            findIter = fields.begin();
            if (findIter == fields.end())
            {
                return null;
            }
            return findIter.Value;
        }

        public CmnAsteroid.CAsteroidField? FindNext()
        {
            if (findIter == fields.end())
            {
                return null;
            }
            ++findIter;
            if (findIter == fields.end())
            {
                return null;
            }
            return findIter.Value;
        }
    }
}

public static partial class CmnAsteroid
{
    public partial class CAsteroidField
    {
        public CAsteroidField()
        {
            zone = null;
            cubeSize = 250;
            fillDist = 1000;
            emptyFreq = 0.0f;
            refCount = 0;
            exclusionMgr = null;
            changes = null;
        }

        protected virtual void Destruct()
        {
            foreach (ref StdPair<uint, CmnAsteroid.CAsteroidCube> entry in cubes)
            {
                entry.second.Delete();
            }
            cubes.clear();
            lootZones.clear();
            flush_changes();
            exclusionMgr?.Delete();
            cubeArch.Delete();
        }

        public void Delete() => Destruct();

        public int AddRef()
        {
            return ++refCount;
        }

        public int Release()
        {
            uint count = (uint)--refCount;
            if (count == 0)
            {
                Delete();
            }
            return (int)count;
        }

        public void load(INI_Reader ini, int size)
        {
            set_cube_size(size);
            while (ini.read_header())
            {
                if (ini.is_header("Cube"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("xaxis_rotation"))
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                rotations.x[i] = ini.get_value_float((uint)i) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.is_value("yaxis_rotation"))
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                rotations.y[i] = ini.get_value_float((uint)i) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.is_value("zaxis_rotation"))
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                rotations.z[i] = ini.get_value_float((uint)i) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.is_value("asteroid"))
                        {
                            Archetype.Asteroid? arch = Archetype.GetAsteroid(Archetype.GetSolarID(new ID_String(ini.get_value_string(0))));
                            if (arch == null)
                            {
                                continue;
                            }
                            arch.load();
                            if (arch.cliObj != null)
                            {
                                arch.cliObj.load(false);
                            }

                            CmnAsteroid.CubeAsteroid asteroid = cubeArch.add_asteroid();
                            asteroid.arch = arch;

                            float x = (float)ini.value_num(1);
                            float y = (float)ini.value_num(2);
                            float z = (float)ini.value_num(3);
                            x = x < -1.0f ? -1.0f : (x > 1.0f ? 1.0f : x);
                            y = y < -1.0f ? -1.0f : (y > 1.0f ? 1.0f : y);
                            z = z < -1.0f ? -1.0f : (z > 1.0f ? 1.0f : z);
                            asteroid.pos = new Vector(x, y, z);
                            asteroid.pos *= (float)(cubeArch.cubeSize * 0.5);

                            Vector rotation;
                            if (ini.is_value_empty(4) || ini.is_value_empty(5) || ini.is_value_empty(6))
                            {
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Common/CAsteroidSystem.cpp", 437,
                                    "invalid rotation specified for an asteroid");
                                rotation = new Vector(0.0f, 0.0f, 0.0f);
                            }
                            else
                            {
                                float rotation_z = (float)ini.value_num(6);
                                float rotation_y = (float)ini.value_num(5);
                                float rotation_x = (float)ini.value_num(4);
                                rotation = new Vector(rotation_x, rotation_y, rotation_z);
                            }
                            asteroid.orient = Matrix3.Identity;
                            asteroid.orient.XRotateLeft(rotation.X * MathConstants.DegreesToRadians);
                            asteroid.orient.YRotateLeft(rotation.Y * MathConstants.DegreesToRadians);
                            asteroid.orient.ZRotateLeft(rotation.Z * MathConstants.DegreesToRadians);

                            asteroid.mine = false;
                            asteroid.instantKill = false;
                            if (!ini.is_value_empty(7))
                            {
                                string? kind = ini.get_value_string(7);
                                if (string.CompareOrdinal(kind, "mine") == 0)
                                {
                                    asteroid.mine = true;
                                }
                                else if (string.CompareOrdinal(kind, "instant_kill") == 0)
                                {
                                    asteroid.instantKill = true;
                                }
                            }
                        }
                    }
                }
                else if (ini.is_header("Exclusion Zones"))
                {
                    if (exclusionMgr == null)
                    {
                        exclusionMgr = new Exclusion.AsteroidExclusionZoneMgr();
                    }
                    while (ini.read_value())
                    {
                        if (ini.is_value("exclusion"))
                        {
                            string? name = ini.get_value_string();
                            Universe.IZone? excluded = Universe.get_zone(system, name);
                            if (excluded == null)
                            {
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField linked to missing Exclusion Zone (%s) in file named (%s)",
                                    "Common/CAsteroidSystem.cpp", 482, name, ini.get_file_name());
                            }
                            else
                            {
                                exclusionMgr.push_back(excluded, zone);
                            }
                        }
                        else if (exclusionMgr.zones.empty())
                        {
                            continue;
                        }
                        else if (ini.is_value("exclude_billboards"))
                        {
                            if (FloatToInt(ini.get_value_float(0)) > 0)
                            {
                                exclusionMgr.back()!.excludeBillboards = true;
                            }
                        }
                        else if (ini.is_value("billboard_count"))
                        {
                            int count = FloatToInt(ini.get_value_float(0));
                            if (count > 0)
                            {
                                exclusionMgr.back()!.billboardCount = (float)count;
                            }
                        }
                        else if (ini.is_value("exclude_dynamic_asteroids"))
                        {
                            if (FloatToInt(ini.get_value_float(0)) > 0)
                            {
                                Exclusion.AsteroidExclusionZone exclusion = exclusionMgr.back()!;
                                int shape = (int)exclusion.zone!.get_shape();
                                if (shape == EXCLUSION_SHAPE_SPHERE || shape == EXCLUSION_SHAPE_ELLIPSOID)
                                {
                                    exclusion.excludeDynamicAsteroids = true;
                                }
                            }
                        }
                        else if (ini.is_value("empty_cube_frequency"))
                        {
                            float frequency = ini.get_value_float(0);
                            if (frequency >= 0.0f)
                            {
                                exclusionMgr.back()!.emptyCubeFrequency = frequency;
                            }
                        }
                    }
                }
                else if (ini.is_header("LootableZone"))
                {
                    CmnAsteroid.LootableZone loot = new();
                    bool dynamic = false;
                    Universe.IZone? loot_zone = null;
                    while (ini.read_value())
                    {
                        if (ini.is_value("dynamic_loot_container"))
                        {
                            loot.dynamicLootContainer.id = CreateID(ini.get_value_string());
                            dynamic = true;
                        }
                        else if (ini.is_value("dynamic_loot_commodity"))
                        {
                            loot.dynamicLootCommodity.id = CreateID(ini.get_value_string());
                            dynamic = true;
                        }
                        else if (ini.is_value("zone"))
                        {
                            loot_zone = Universe.get_non_const_zone(system, ini.get_value_string());
                        }
                        else if (ini.is_value("dynamic_loot_count"))
                        {
                            int min = FloatToInt(ini.get_value_float(0));
                            int max = FloatToInt(ini.get_value_float(1));
                            if (min < 1)
                            {
                                min = 1;
                            }
                            if (max < 1)
                            {
                                max = 1;
                            }
                            if (max < min)
                            {
                                min = max;
                            }
                            loot.dynamicLootCountMin = min;
                            loot.dynamicLootCountMax = max;
                        }
                        else if (ini.is_value("dynamic_loot_difficulty"))
                        {
                            int difficulty = FloatToInt(ini.get_value_float(0));
                            if (difficulty < 1)
                            {
                                difficulty = 1;
                            }
                            else if (difficulty > 100)
                            {
                                difficulty = 100;
                            }
                            loot.dynamicLootDifficulty = difficulty;
                        }
                    }
                    if (!dynamic)
                    {
                    }
                    else if (loot_zone != null)
                    {
                        loot_zone.set_lootable(loot);
                        lootZones.push_back(loot_zone);
                    }
                    else if (zone != null)
                    {
                        zone.set_lootable(loot);
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: loot zone information attached to asteroid field (%s) that has no zone",
                            "Common/CAsteroidSystem.cpp", 601, ini.get_file_name());
                    }
                }
            }
        }

        internal void update(float delta)
        {
            foreach (ref StdPair<uint, CmnAsteroid.CAsteroidCube> entry in cubes)
            {
                CmnAsteroid.CAsteroidCube cube = entry.second;
                if (cube.get_state() == CubeState.CUBE_UNVISITED)
                {
                    cube.time += delta;
                    cube.set_state(cube.time > CUBE_EXPIRY_TIME ? CubeState.CUBE_EXPIRED : CubeState.CUBE_ALIVE);
                }
            }
        }

        public CmnAsteroid.asteroid_marker? get_changes()
        {
            if (changes != null)
            {
                return changes;
            }
            CmnAsteroid.asteroid_marker? last = null;
            foreach (ref StdPair<uint, CmnAsteroid.CAsteroidCube> entry in cubes)
            {
                CmnAsteroid.asteroid_marker? list = entry.second.get_changes();
                if (list == null)
                {
                    continue;
                }
                if (changes == null)
                {
                    changes = list;
                    last = list;
                }
                else
                {
                    while (last!.next != null)
                    {
                        last = last.next;
                    }
                    last.next = list;
                }
            }
            return changes;
        }

        public float get_immersion(in Vector position)
        {
            if (zone == null)
            {
                return 1.0f;
            }
            return zone.get_immersion(position);
        }

        public bool near_field(in Vector position)
        {
            if (zone == null)
            {
                return true;
            }
            float range = (cubeSize + fillDist) * 1.74f;
            Vector offset = position - zone.get_position();
            float radius = zone.get_radius() + range;
            float distance_sq = offset.MagnitudeSquared();
            if (distance_sq > radius * radius)
            {
                return false;
            }
            float distance = (float)global::System.Math.Sqrt((double)distance_sq);
            float edge = 0.0f;
            if (distance > 0.0001f)
            {
                offset *= (float)(1.0 / distance);
                edge = distance - zone.get_edge_distance(offset);
            }
            return edge <= range;
        }

        public float near_field_fraction(in Vector position, float range)
        {
            if (zone == null)
            {
                return 1.0f;
            }
            float limit = range > 0.0f ? range : (cubeSize + fillDist) * 1.2f;
            Vector offset = position - zone.get_position();
            float radius = zone.get_radius() + limit;
            float distance_sq = offset.MagnitudeSquared();
            if (distance_sq > radius * radius)
            {
                return 0.0f;
            }
            float distance = (float)global::System.Math.Sqrt((double)distance_sq);
            float edge = 0.0f;
            if (distance > 0.0001f)
            {
                offset *= (float)(1.0 / distance);
                edge = distance - zone.get_edge_distance(offset);
            }
            if (edge <= limit)
            {
                return 1.0f - edge / limit;
            }
            return 0.0f;
        }

        public void flush_changes()
        {
            StdMap<uint, CmnAsteroid.CAsteroidCube>.Iterator it = cubes.begin();
            while (it != cubes.end())
            {
                if (it.Value.second.get_state() == CubeState.CUBE_EXPIRED)
                {
                    it.Value.second.Delete();
                    it = cubes.erase(it);
                }
                else
                {
                    it.Value.second.set_state(CubeState.CUBE_UNVISITED);
                    ++it;
                }
            }
            changes?.Delete();
            changes = null;
        }

        public void populate_asteroids(in Vector position, in Vector direction)
        {
            Vector cube = closest_cube_pos(position);
            float max_distance_sq = (float)((get_cube_size() * 0.99) * (get_cube_size() * 0.99));
            int dx = position.X > cube.X ? cubeSize : -cubeSize;
            int dy = position.Y > cube.Y ? cubeSize : -cubeSize;
            int dz = position.Z > cube.Z ? cubeSize : -cubeSize;
            for (int i = 0; i < 2; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        Vector center = cube;
                        if (k != 0)
                        {
                            center.X += dx;
                        }
                        if (j != 0)
                        {
                            center.Y += dy;
                        }
                        if (i != 0)
                        {
                            center.Z += dz;
                        }
                        populate_asteroids_internal(position, center, max_distance_sq);
                    }
                }
            }
            Vector ahead = position + direction * (float)cubeSize * 1.25f;
            populate_asteroids_internal(position, closest_cube_pos(ahead), 1000000.0f);
        }

        internal void populate_asteroids_internal(in Vector position, in Vector cube_position, float max_distance_squared)
        {
            bool populate = true;
            float frequency = emptyFreq;
            if (exclusionMgr != null)
            {
                float density = -1.0f;
                populate = !exclusionMgr.is_excluded(cube_position, EXCLUDE_CMN_ASTEROID, ref density);
                if (populate && density >= 0.0f)
                {
                    frequency = density;
                }
            }

            uint cube_id = compute_cube_id(cube_position);
            if (cube_id == 0 || !populate)
            {
                return;
            }
            StdMap<uint, CmnAsteroid.CAsteroidCube>.Iterator it = cubes.find(cube_id);
            if (it != cubes.end())
            {
                CubeState state = it.Value.second.get_state();
                if (state != CubeState.CUBE_CREATED && state != CubeState.CUBE_ALIVE && (position - cube_position).MagnitudeSquared() < max_distance_squared)
                {
                    it.Value.second.set_state(CubeState.CUBE_ALIVE);
                    it.Value.second.time = 0.0f;
                }
            }
            else if ((position - cube_position).MagnitudeSquared() < max_distance_squared && get_immersion(cube_position) != 0.0f)
            {
                CmnAsteroid.CAsteroidCube cube = cubes.insert(new StdPair<uint, CmnAsteroid.CAsteroidCube>(cube_id, new CmnAsteroid.CAsteroidCube(this))).first.Value.second;
                cube.set_state(CubeState.CUBE_CREATED);
                cube.set_size(cubeSize);
                cube.set_system(system);
                cube.init(cube_position, cube_id, cubeArch, rotations, frequency);
            }
        }

        public Universe.IZone? get_lootable_zone(in Vector position)
        {
            foreach (Universe.IZone? loot_zone in lootZones)
            {
                if (loot_zone!.get_immersion(position) != 0.0f)
                {
                    return loot_zone;
                }
            }
            if (zone != null && zone.get_lootable() != null)
            {
                return zone;
            }
            return null;
        }

        public Vector closest_cube_pos(in Vector position)
        {
            int x = round_coord(position.X);
            int y = round_coord(position.Y);
            int z = round_coord(position.Z);
            int half = FloatToInt((cubeSize + 1.0f) * 0.5f);
            Vector closest = default;
            closest.X = (float)closest_cube_coord(x, cubeSize, half);
            closest.Y = (float)closest_cube_coord(y, cubeSize, half);
            closest.Z = (float)closest_cube_coord(z, cubeSize, half);
            return closest;
        }

        public CmnAsteroid.CAsteroidCube? find_cube(uint cube_id)
        {
            StdMap<uint, CmnAsteroid.CAsteroidCube>.Iterator it = cubes.find(cube_id);
            return it != cubes.end() ? it.Value.second : null;
        }
    }
}

public static partial class CmnAsteroid
{
    public partial class CAsteroidCube
    {
        public CAsteroidCube(CmnAsteroid.CAsteroidField? owner)
        {
            state = CubeState.CUBE_UNVISITED;
            field = owner;
        }

        protected virtual void Destruct()
        {
            foreach (CAsteroid? asteroid in asteroids)
            {
                asteroid!.Release();
            }
            asteroids.clear();
        }

        public void Delete() => Destruct();

        public void init(in Vector center, uint cube_id, CmnAsteroid.AsteroidCubeArch? arch, CmnAsteroid.AxisRotations rotations, float empty_freq)
        {
            id = cube_id;
            pos = center;
            time = 0.0f;
            orient = Matrix3.Identity;
            empty = !compute_cube_orientation(id, ref orient, rotations, empty_freq);
            if (empty)
            {
                return;
            }
            CFLIDMaker? maker = CFLIDMaker.GetInstance();
            foreach (CmnAsteroid.CubeAsteroid cube_asteroid in arch!.asteroids)
            {
                CAsteroid.CreateParms parms = new();
                parms.cubeID = id;
                Vector offset = orient * cube_asteroid.pos;
                if (!compute_asteroid_id(offset, ref parms.asteroidID))
                {
                    continue;
                }
                string name = Text.Fit(CFormat.Sprintf("%i%i", (int)parms.cubeID, (int)parms.asteroidID), 32 - 1);
                parms.id = maker!.CreateStaticID(name);
                parms.ownerField = field;
                parms.objectDB = null;
                parms.ownerPlayer = 0;
                parms.position = center + offset;
                parms.orientation = orient * cube_asteroid.orient;
                parms.velocity = new Vector(0.0f, 0.0f, 0.0f);
                parms.angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
                parms.mine = cube_asteroid.mine;
                parms.instantKill = cube_asteroid.instantKill;

                CAsteroid asteroid = (CAsteroid)CObject.Alloc(CObject.Class.CASTEROID_OBJECT)!;
                asteroid.set_system(system);
                asteroid.open(cube_asteroid.arch);
                cube_asteroid.arch!.create_instance(asteroid);
                asteroid.init(parms);
                asteroids.push_back(asteroid);
            }
        }

        public CmnAsteroid.asteroid_marker? get_changes()
        {
            if (empty || (state != CubeState.CUBE_CREATED && state != CubeState.CUBE_EXPIRED))
            {
                return null;
            }
            CmnAsteroid.asteroid_marker? first = null;
            CmnAsteroid.asteroid_marker? last = null;
            foreach (CAsteroid? asteroid in asteroids)
            {
                CmnAsteroid.asteroid_marker marker = new();
                marker.cube = id;
                marker.id = asteroid!.get_asteroid_id();
                marker.@object = asteroid.get_id();
                marker.active = state == CubeState.CUBE_CREATED;
                marker.mine = asteroid.is_mine();
                marker.instantKill = asteroid.is_instant_kill();
                if (first == null)
                {
                    first = marker;
                }
                else
                {
                    last!.next = marker;
                }
                last = marker;
            }
            return first;
        }

        public CmnAsteroid.CubeState get_state()
        {
            return state;
        }

        public uint get_id()
        {
            return id;
        }

        public void set_size(int cube_size)
        {
            size = cube_size;
        }

        public void set_state(CmnAsteroid.CubeState cube_state)
        {
            state = cube_state;
        }

        private bool compute_asteroid_id(in Vector position, ref uint asteroid_id)
        {
            int x = round_coord(position.X);
            int y = round_coord(position.Y);
            int z = round_coord(position.Z);
            uint ax = (uint)((x < 0 ? -x : x) >> 1);
            uint ay = (uint)((y < 0 ? -y : y) >> 1);
            uint az = (uint)((z < 0 ? -z : z) >> 1);
            if (ax > 0x1FF || ay > 0x1FF || az > 0x1FF)
            {
                return false;
            }
            if (x < 0)
            {
                ax |= 0x200;
            }
            if (y < 0)
            {
                ay |= 0x200;
            }
            if (z < 0)
            {
                az |= 0x200;
            }
            asteroid_id = (ax << 20) | (ay << 10) | az;
            return true;
        }
    }
}

internal static partial class CAsteroidSystem_cpp
{
    internal static StdMap<uint, CmnAsteroid.CAsteroidSystem> asteroid_systems = new(() => new CmnAsteroid.CAsteroidSystem());

    public partial class CubeRandom
    {
        public void set_seed(uint new_seed)
        {
            seed = new_seed;
        }

        public int rand()
        {
            seed = seed * 214013u + 2531011u;
            return (int)((seed >> 16) & 0x7FFF);
        }

        public uint seed = 0;
    }

    internal static CubeRandom cube_random = new();
    internal const uint POPULATING_OBJECT_TYPES = 8323072;
    internal const float CUBE_EXPIRY_TIME = 3.0f;
    internal const Exclusion.ExcludeObjectType EXCLUDE_CMN_ASTEROID = (Exclusion.ExcludeObjectType)1;
    internal const int EXCLUSION_SHAPE_SPHERE = 1;
    internal const int EXCLUSION_SHAPE_ELLIPSOID = 2;

    internal static int clamp_rotation(int index)
    {
        if (index < 0)
        {
            return 0;
        }
        if (index > 3)
        {
            return 3;
        }
        return index;
    }

    internal static int round_coord(float coord)
    {
        return FloatToInt(coord > 0.0f ? coord + 0.1f : coord - 0.1f);
    }
}
