
namespace Liberty.Game.Server;
using static Liberty.Game.Server.SrvAsteroid_cpp;

public static partial class SrvAsteroid
{
    public partial class AsteroidCube : IClone<AsteroidCube>
    {
        public AsteroidCube()
        {
            system = 0;
        }

        public uint system;
        public StdMap<uint, GameObject?> asteroids = new();

        public AsteroidCube Clone()
        {
            AsteroidCube copy = new AsteroidCube();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(AsteroidCube other)
        {
            system = other.system;
            asteroids.CopyFrom(other.asteroids);
        }
    }

    public partial class SrvAsteroidField
    {
        public SrvAsteroidField()
        {
            commonField = null;
            cubeSize = 250;
            system = 0;
        }

        public CmnAsteroid.CAsteroidField? commonField;
        public StdMap<uint, SrvAsteroid.AsteroidCube> cubes = new(() => new SrvAsteroid.AsteroidCube());
        public int cubeSize;
        public uint system;
    }
}

public static partial class SrvAsteroid
{
    public static void Load(uint system, string? file)
    {
        StdMap<uint, SrvAsteroid.SrvAsteroidSystem>.Iterator it = asteroidSystems.find(system);
        if (it != asteroidSystems.end())
        {
            it.Value.second.AddRef();
            return;
        }

        SrvAsteroid.SrvAsteroidSystem asteroidSystem = AddAsteroidSystem(system);
        asteroidSystem.set_sys_id(system);
        asteroidSystem.load(file);
    }

    public static void Unload(uint system)
    {
        StdMap<uint, SrvAsteroid.SrvAsteroidSystem>.Iterator it = asteroidSystems.find(system);
        if (it == asteroidSystems.end())
        {
            return;
        }
        if (it.Value.second.Release() != 0)
        {
            return;
        }
        it.Value.second.Delete();
        asteroidSystems.erase(it);
    }

    public static void Update(IObjDB? database)
    {
        StdMap<uint, SrvAsteroid.SrvAsteroidSystem>.Iterator it = asteroidSystems.find(database.get_system().get_id());
        if (it != asteroidSystems.end())
        {
            it.Value.second.update();
        }
    }

    public static void Attach(uint system)
    {
        CmnAsteroid.CAsteroidSystem? cmnSystem = CmnAsteroid.Find(system);
        if (cmnSystem == null)
        {
            return;
        }

        cmnSystem.AddRef();
        SrvAsteroid.SrvAsteroidSystem asteroidSystem = AddAsteroidSystem(system);
        asteroidSystem.set_cmn_system(cmnSystem);
        asteroidSystem.map_asteroid_fields();
        cmnSystem.Release();
    }
}

public static partial class SrvAsteroid
{
    public partial class SrvAsteroidSystem
    {
        public SrvAsteroidSystem()
        {
            cmnSystem = null;
            sysID = 0;
            refCount = 0;
        }

        protected virtual void Destruct()
        {
            if (cmnSystem != null)
            {
                cmnSystem.Release();
            }

            foreach (SrvAsteroid.SrvAsteroidField? serverField in fields)
            {
                serverField?.Delete();
            }
            fields.clear();
        }

        public void Delete() => Destruct();

        public void load(string? file)
        {
            INI_Reader ini = new INI_Reader();
            string path = "";
            GetFileSysPath(ref path, file, DALib.Data);
            if (!ini.open(path, false))
            {
                return;
            }

            while (ini.read_header())
            {
                if (!ini.is_header("Asteroids"))
                {
                    continue;
                }

                string fieldFile = "";
                string zoneName = "";
                while (ini.read_value())
                {
                    if (ini.is_value("file"))
                    {
                        fieldFile = Text.Fit(ini.get_value_string(), 256 - 1);
                    }
                    else if (ini.is_value("zone"))
                    {
                        zoneName = Text.Fit(ini.get_value_string(), 64 - 1);
                    }
                }

                if (fieldFile.Length == 0 || zoneName.Length == 0)
                {
                    continue;
                }

                Universe.IZone? zone = Universe.get_zone(zoneName);
                if (zone == null)
                {
                    SERVER_ERROR("Server/Space/SrvAsteroid.cpp", 217, "AsteroidField linked to missing Zone (%s)", zoneName);
                    continue;
                }

                CmnAsteroid.CAsteroidField? cmnField = CmnAsteroid.CreateAsteroidField(sysID);
                SrvAsteroid.SrvAsteroidField serverField = new SrvAsteroid.SrvAsteroidField();
                fields.push_back(serverField);
                serverField.set_field(cmnField);
                serverField.system = sysID;
                cmnField.set_zone(zone);
                serverField.load(fieldFile);
            }
        }

        public void update()
        {
            foreach (SrvAsteroid.SrvAsteroidField? serverField in fields)
            {
                serverField.update();
            }
        }

        public void set_sys_id(uint system)
        {
            sysID = system;
        }

        public void set_cmn_system(CmnAsteroid.CAsteroidSystem? system)
        {
            cmnSystem = system;
            if (system == null)
            {
                sysID = 0;
                return;
            }
            system.AddRef();
            sysID = system.system;
        }

        public void map_asteroid_fields()
        {
            for (CmnAsteroid.CAsteroidField? cmnField = cmnSystem.FindFirst(); cmnField != null; cmnField = cmnSystem.FindNext())
            {
                cmnField.AddRef();
                SrvAsteroid.SrvAsteroidField serverField = new SrvAsteroid.SrvAsteroidField();
                fields.push_back(serverField);
                serverField.set_field(cmnField);
                serverField.system = sysID;
                cmnField.Release();
            }
        }

        public void AddRef()
        {
            ++refCount;
        }

        public int Release()
        {
            return --refCount;
        }
    }
}

public static partial class SrvAsteroid
{
    public partial class SrvAsteroidField
    {
        protected virtual void Destruct()
        {
            if (commonField != null)
            {
                commonField.Release();
            }
            for (var it = cubes.rbegin(); it != cubes.rend(); ++it)
            {
                it.Value.second.Delete();
            }
            cubes.clear();
        }

        public void Delete() => Destruct();

        public void load(string? file)
        {
            INI_Reader ini = new INI_Reader();
            string path = "";
            GetFileSysPath(ref path, file, DALib.Data);
            if (!ini.open(path, false))
            {
                return;
            }

            int fillDist = 0;
            int emptyCubeFrequency = 0;
            INI_Reader.State state = new INI_Reader.State();
            ini.get_state(state);
            while (ini.read_header())
            {
                if (!ini.is_header("Field"))
                {
                    continue;
                }

                while (ini.read_value())
                {
                    if (ini.is_value("cube_size"))
                    {
                        cubeSize = FloatToInt(ini.get_value_float(0));
                    }
                    else if (ini.is_value("fill_dist"))
                    {
                        fillDist = FloatToInt(ini.get_value_float(0));
                    }
                    else if (ini.is_value("empty_cube_frequency"))
                    {
                        emptyCubeFrequency = FloatToInt(ini.get_value_float(0));
                    }
                }
            }

            if (commonField != null)
            {
                ini.set_state(state);
                commonField.load(ini, cubeSize);
                commonField.set_fill_dist(fillDist);
                commonField.set_empty_freq((float)emptyCubeFrequency);
            }
        }

        public void update()
        {
            for (CmnAsteroid.asteroid_marker? marker = commonField.get_changes(); marker != null; marker = marker.next)
            {
                StdPair<StdMap<uint, SrvAsteroid.AsteroidCube>.Iterator, bool> inserted = cubes.try_emplace(marker.cube);
                SrvAsteroid.AsteroidCube cube = inserted.first.Value.second;
                if (inserted.second)
                {
                    CmnAsteroid.CAsteroidCube? cmnCube = commonField.find_cube(marker.cube);
                    if (cmnCube != null)
                    {
                        cube.system = system;
                    }
                }
                cube.update(marker);
            }

            for (StdMap<uint, SrvAsteroid.AsteroidCube>.Iterator it = cubes.begin(); it != cubes.end();)
            {
                if (it.Value.second.asteroids.empty())
                {
                    it.Value.second.Delete();
                    it = cubes.erase(it);
                }
                else
                {
                    ++it;
                }
            }
        }

        public void set_field(CmnAsteroid.CAsteroidField? cmn_field)
        {
            commonField = cmn_field;
            if (cmn_field != null)
            {
                cmn_field.AddRef();
                cubeSize = cmn_field.get_cube_size();
            }
        }
    }
}

public static partial class SrvAsteroid
{
    public partial class AsteroidCube
    {
        protected virtual void Destruct()
        {
            foreach (ref StdPair<uint, GameObject?> entry in asteroids)
            {
                entry.second.kill();
            }
            asteroids.clear();
        }

        public void Delete() => Destruct();

        public void update(CmnAsteroid.asteroid_marker? marker)
        {
            StdMap<uint, GameObject?>.Iterator it = asteroids.find(marker.id);
            if (!marker.active)
            {
                if (it != asteroids.end())
                {
                    it.Value.second.kill();
                    asteroids.erase(it);
                }
                return;
            }

            if (it != asteroids.end())
            {
                return;
            }

            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return;
            }

            GameObject? @object;
            if (marker.mine)
            {
                SrvAsteroid.MedMine? mine = (SrvAsteroid.MedMine?)starSystem.create_asteroid_mine(marker.@object);
                mine.init(((Archetype.Asteroid)mine.cobject().get_archetype()).get_detect_radius(), system);
                @object = mine;
            }
            else
            {
                @object = starSystem.create_asteroid(marker.@object);
            }
            asteroids[marker.id] = @object;
        }
    }
}

public static partial class SrvAsteroid
{
    public partial class MedAsteroid
    {
        public override void instantiate_cobject(Archetype.Root? archetype)
        {
        }

        public override void set_cobject(uint id)
        {
            CBase_state.cobj = CObject.Find(id, CObject.Class.CASTEROID_OBJECT);
        }
    }
}

public static partial class SrvAsteroid
{
    public partial class MedMine
    {
        public MedMine()
        {
            phantom = null;
            ships = 0;
            direction = new Vector(0.0f, 0.0f, 0.0f);
            explosion = null;
            timer = 1.0f;
            interval = 1.0f;
            scale = 0.0f;
        }

        protected override void Destruct()
        {
            PhySys.DestroyPhantom(phantom);
            phantom = null;
            base.Destruct();
        }

        public override void instantiate_cobject(Archetype.Root? archetype)
        {
        }

        public override void set_cobject(uint id)
        {
            CBase_state.cobj = CObject.Find(id, CObject.Class.CASTEROID_OBJECT);
        }

        public void init(float radius, uint system)
        {
            ships = 0;

            PhySys.PhantomParms parms = new PhySys.PhantomParms();
            parms.system = system;
            parms.position = get_position();
            parms.callback = this;
            PhySys.CreatePhantom(parms, radius, ref phantom);
            PhySys.AttachPhantom(CBase_state.cobj, phantom);
            PhySys.SetCollisionStatePhantom(phantom, true);

            Archetype.Asteroid archetype = (Archetype.Asteroid)CBase_state.cobj.get_archetype();
            explosion = Archetype.GetExplosion(archetype.explosionArch);
            scale = archetype.get_offset_dist();
            interval = archetype.get_recharge_time();
            timer = interval;
        }

        public override bool update(float delta)
        {
            if (timer < interval)
            {
                timer += delta;
            }

            if (ships > 0 && timer >= interval)
            {
                if (IsDamagingExplosion(explosion))
                {
                    ExplosionDamageEvent @event = new ExplosionDamageEvent();
                    @event.projectileID = get_id();
                    @event.attackerID = get_id();
                    @event.cause = DC_MINE;
                    @event.position = get_position();
                    @event.explosion = explosion;
                    starSystem.explosion(@event);
                }

                FLPACKET_EXPLODEASTEROIDMINE packet = new FLPACKET_EXPLODEASTEROIDMINE();
                packet.id = get_id();
                packet.position = direction * scale;
                starSystem.explode_asteroid_mine(packet);
                timer = 0.0f;
            }
            return !is_dead();
        }

        public virtual void enter(CObject? @object)
        {
            CObject? root = GetRoot(@object);
            if (root != null && CObjectCast<CShip>(root) != null)
            {
                direction = @object.get_position() - get_position();
                direction.Normalize();
                ships++;
            }
        }

        public virtual void leave(CObject? @object)
        {
            CObject? root = GetRoot(@object);
            if (root != null && CObjectCast<CShip>(root) != null)
            {
                ships--;
            }
        }
    }
}

internal static partial class SrvAsteroid_cpp
{
    internal static StdMap<uint, SrvAsteroid.SrvAsteroidSystem> asteroidSystems = new(() => new SrvAsteroid.SrvAsteroidSystem());

    internal static SrvAsteroid.SrvAsteroidSystem AddAsteroidSystem(uint system)
    {
        SrvAsteroid.SrvAsteroidSystem asteroidSystem = asteroidSystems.try_emplace(system).first.Value.second;
        asteroidSystem.AddRef();
        return asteroidSystem;
    }
}
