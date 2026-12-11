
using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.SrvAsteroid_cpp;

public static partial class SrvAsteroid
{
    public partial class AsteroidCube
    {
        public AsteroidCube()
        {
            system = 0;
        }

        public uint system;
        public SortedDictionary<uint, GameObject> asteroids = new();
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
        public SortedDictionary<uint, SrvAsteroid.AsteroidCube> cubes = new();
        public int cubeSize;
        public uint system;
    }
}

public static partial class SrvAsteroid
{
    public static void Load(uint system, string? file)
    {
        if (ServerModule.Current.asteroidSystems.TryGetValue(system, out SrvAsteroid.SrvAsteroidSystem? loaded))
        {
            loaded.AddRef();
            return;
        }

        SrvAsteroid.SrvAsteroidSystem asteroidSystem = AddAsteroidSystem(system);
        asteroidSystem.set_sys_id(system);
        asteroidSystem.load(file);
    }

    public static void Unload(uint system)
    {
        if (!ServerModule.Current.asteroidSystems.TryGetValue(system, out SrvAsteroid.SrvAsteroidSystem? asteroidSystem))
        {
            return;
        }
        if (asteroidSystem.Release() != 0)
        {
            return;
        }
        asteroidSystem.Delete();
        ServerModule.Current.asteroidSystems.Remove(system);
    }

    public static void Update(IObjDB? database)
    {
        if (ServerModule.Current.asteroidSystems.TryGetValue(database.get_system().get_id(), out SrvAsteroid.SrvAsteroidSystem? asteroidSystem))
        {
            asteroidSystem.update();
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

            foreach (SrvAsteroid.SrvAsteroidField serverField in fields)
            {
                serverField.Delete();
            }
            fields.Clear();
        }

        public void Delete() => Destruct();

        public void load(string? file)
        {
            INI_Reader ini = new INI_Reader();
            string path = "";
            GetFileSysPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (!ini.open(path))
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
                        fieldFile = ini.get_value_string()!;
                    }
                    else if (ini.is_value("zone"))
                    {
                        zoneName = ini.get_value_string()!;
                    }
                }

                if (fieldFile.Length == 0 || zoneName.Length == 0)
                {
                    continue;
                }

                Universe.IZone? zone = Universe.get_zone(zoneName);
                if (zone == null)
                {
                    SERVER_ERROR("Server/Space/SrvAsteroid.cpp", 217, $"AsteroidField linked to missing Zone ({zoneName})");
                    continue;
                }

                CmnAsteroid.CAsteroidField? cmnField = CmnAsteroid.CreateAsteroidField(sysID);
                SrvAsteroid.SrvAsteroidField serverField = new SrvAsteroid.SrvAsteroidField();
                fields.Add(serverField);
                serverField.set_field(cmnField);
                serverField.system = sysID;
                cmnField.set_zone(zone);
                serverField.load(fieldFile);
            }
        }

        public void update()
        {
            foreach (SrvAsteroid.SrvAsteroidField serverField in fields)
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
                fields.Add(serverField);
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
            foreach (SrvAsteroid.AsteroidCube cube in global::System.Linq.Enumerable.Reverse(cubes.Values))
            {
                cube.Delete();
            }
            cubes.Clear();
        }

        public void Delete() => Destruct();

        public void load(string? file)
        {
            INI_Reader ini = new INI_Reader();
            string path = "";
            GetFileSysPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (!ini.open(path))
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
                if (!cubes.TryGetValue(marker.cube, out SrvAsteroid.AsteroidCube? cube))
                {
                    cube = new SrvAsteroid.AsteroidCube();
                    cubes.Add(marker.cube, cube);
                    CmnAsteroid.CAsteroidCube? cmnCube = commonField.find_cube(marker.cube);
                    if (cmnCube != null)
                    {
                        cube.system = system;
                    }
                }
                cube.update(marker);
            }

            List<uint> empty = new();
            foreach ((uint id, SrvAsteroid.AsteroidCube cube) in cubes)
            {
                if (cube.asteroids.Count == 0)
                {
                    cube.Delete();
                    empty.Add(id);
                }
            }
            foreach (uint id in empty)
            {
                cubes.Remove(id);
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
            foreach (GameObject asteroid in asteroids.Values)
            {
                asteroid.kill();
            }
            asteroids.Clear();
        }

        public void Delete() => Destruct();

        public void update(CmnAsteroid.asteroid_marker? marker)
        {
            if (!marker.active)
            {
                if (asteroids.Remove(marker.id, out GameObject? gone))
                {
                    gone.kill();
                }
                return;
            }

            if (asteroids.ContainsKey(marker.id))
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
            asteroids[marker.id] = @object!;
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

public sealed partial class ServerModule
{
    internal readonly Dictionary<uint, SrvAsteroid.SrvAsteroidSystem> asteroidSystems = new();
}

internal static partial class SrvAsteroid_cpp
{
    internal static SrvAsteroid.SrvAsteroidSystem AddAsteroidSystem(uint system)
    {
        if (!ServerModule.Current.asteroidSystems.TryGetValue(system, out SrvAsteroid.SrvAsteroidSystem? asteroidSystem))
        {
            asteroidSystem = new SrvAsteroid.SrvAsteroidSystem();
            ServerModule.Current.asteroidSystems.Add(system, asteroidSystem);
        }
        asteroidSystem.AddRef();
        return asteroidSystem;
    }
}
