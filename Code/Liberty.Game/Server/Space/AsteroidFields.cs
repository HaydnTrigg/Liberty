using System.Collections.Generic;

namespace Liberty.Game.Server.Space;

public static class AsteroidFields
{
    public class Asteroid : ServerObject
    {
        public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
        {
        }

        public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
        {
        }

        public override void ProcessExplosionDamage(ExplosionDamageEvent explosion, DamageList damage)
        {
        }

        public override void ApplyDamageList(DamageList damage)
        {
        }

        public override void CreateCommonObject(Archetype.Root? archetype)
        {
        }

        public override void LinkCommonObject(uint id)
        {
            Link.CommonObject = GameObject.Find(id, GameObject.Class.Asteroid);
        }
    }

    public class AsteroidMine : ServerObject, PhysicsSystem.IPhantomCallback
    {
        public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
        {
        }

        public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
        {
        }

        public override void ProcessExplosionDamage(ExplosionDamageEvent explosion, DamageList damage)
        {
        }

        public object? Phantom;
        public uint ShipsInside;
        public Vector LastShipDirection;
        public Archetype.Explosion? Explosion;
        public float TimeSinceExplosion;
        public float RechargeTime;
        public float ExplosionOffset;

        public AsteroidMine()
        {
            Phantom = null;
            ShipsInside = 0;
            LastShipDirection = new Vector(0.0f, 0.0f, 0.0f);
            Explosion = null;
            TimeSinceExplosion = 1.0f;
            RechargeTime = 1.0f;
            ExplosionOffset = 0.0f;
        }

        protected override void Destruct()
        {
            PhysicsSystem.DestroyPhantom(Phantom);
            Phantom = null;
            base.Destruct();
        }

        public override void CreateCommonObject(Archetype.Root? archetype)
        {
        }

        public override void LinkCommonObject(uint id)
        {
            Link.CommonObject = GameObject.Find(id, GameObject.Class.Asteroid);
        }

        public void Initialize(float radius, uint system)
        {
            ShipsInside = 0;

            PhysicsSystem.PhantomParameters parameters = new PhysicsSystem.PhantomParameters();
            parameters.System = system;
            parameters.Position = GetPosition();
            parameters.Callback = this;
            PhysicsSystem.CreatePhantom(parameters, radius, ref Phantom);
            PhysicsSystem.AttachPhantom(Link.CommonObject, Phantom);
            PhysicsSystem.SetPhantomCollisionState(Phantom, true);

            Archetype.Asteroid archetype = (Archetype.Asteroid)Link.CommonObject.GetArchetype();
            Explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            ExplosionOffset = archetype.GetExplosionOffset();
            RechargeTime = archetype.GetRechargeTime();
            TimeSinceExplosion = RechargeTime;
        }

        public override bool Update(float delta)
        {
            if (TimeSinceExplosion < RechargeTime)
            {
                TimeSinceExplosion += delta;
            }

            if (ShipsInside > 0 && TimeSinceExplosion >= RechargeTime)
            {
                if (IsDamagingExplosion(Explosion))
                {
                    ExplosionDamageEvent @event = new ExplosionDamageEvent();
                    @event.SourceId = GetId();
                    @event.AttackerId = GetId();
                    @event.Cause = DamageCause.Mine;
                    @event.Position = GetPosition();
                    @event.Explosion = Explosion;
                    StarSystem.Explosion(@event);
                }

                ExplodeAsteroidMinePacket packet = new ExplodeAsteroidMinePacket();
                packet.AsteroidId = GetId();
                packet.Position = LastShipDirection * ExplosionOffset;
                StarSystem.ExplodeAsteroidMine(packet);
                TimeSinceExplosion = 0.0f;
            }
            return !IsDead();
        }

        public virtual void Enter(GameObject? @object)
        {
            GameObject? root = Hierarchy.GetRoot(@object);
            if (root != null && ObjectCast.To<Ship>(root) != null)
            {
                LastShipDirection = @object.GetPosition() - GetPosition();
                LastShipDirection.Normalize();
                ShipsInside++;
            }
        }

        public virtual void Leave(GameObject? @object)
        {
            GameObject? root = Hierarchy.GetRoot(@object);
            if (root != null && ObjectCast.To<Ship>(root) != null)
            {
                ShipsInside--;
            }
        }
    }

    public class SystemFields
    {
        public CommonAsteroids.AsteroidSystem? CommonSystem;
        public global::System.Collections.Generic.List<AsteroidFields.Field> Fields = new();
        public uint SystemId;
        public int ReferenceCount;

        public SystemFields()
        {
            CommonSystem = null;
            SystemId = 0;
            ReferenceCount = 0;
        }

        protected virtual void Destruct()
        {
            if (CommonSystem != null)
            {
                CommonSystem.Release();
            }

            foreach (AsteroidFields.Field serverField in Fields)
            {
                serverField.Delete();
            }
            Fields.Clear();
        }

        public void Delete() => Destruct();

        public void Load(string? file)
        {
            IniFileReader ini = new IniFileReader();
            string path = "";
            GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (!ini.Open(path))
            {
                return;
            }

            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("Asteroids"))
                {
                    continue;
                }

                string fieldFile = "";
                string zoneName = "";
                while (ini.ReadValue())
                {
                    if (ini.IsValue("file"))
                    {
                        fieldFile = ini.GetValueString()!;
                    }
                    else if (ini.IsValue("zone"))
                    {
                        zoneName = ini.GetValueString()!;
                    }
                }

                if (fieldFile.Length == 0 || zoneName.Length == 0)
                {
                    continue;
                }

                Universe.Zone? zone = Universe.GetZone(zoneName);
                if (zone == null)
                {
                    GameLog.Error($"AsteroidField linked to missing Zone ({zoneName})");
                    continue;
                }

                CommonAsteroids.AsteroidField? commonField = CommonAsteroids.CreateAsteroidField(SystemId);
                AsteroidFields.Field serverField = new AsteroidFields.Field();
                Fields.Add(serverField);
                serverField.SetField(commonField);
                serverField.System = SystemId;
                commonField.SetZone(zone);
                serverField.Load(fieldFile);
            }
        }

        public void Update()
        {
            foreach (AsteroidFields.Field serverField in Fields)
            {
                serverField.Update();
            }
        }

        public void SetSystemId(uint system)
        {
            SystemId = system;
        }

        public void SetCommonSystem(CommonAsteroids.AsteroidSystem? system)
        {
            CommonSystem = system;
            if (system == null)
            {
                SystemId = 0;
                return;
            }
            system.AddReference();
            SystemId = system.System;
        }

        public void MapAsteroidFields()
        {
            for (CommonAsteroids.AsteroidField? commonField = CommonSystem.FindFirst(); commonField != null; commonField = CommonSystem.FindNext())
            {
                commonField.AddReference();
                AsteroidFields.Field serverField = new AsteroidFields.Field();
                Fields.Add(serverField);
                serverField.SetField(commonField);
                serverField.System = SystemId;
                commonField.Release();
            }
        }

        public void AddReference()
        {
            ++ReferenceCount;
        }

        public int Release()
        {
            return --ReferenceCount;
        }
    }

    public class Cube
    {
        public Cube()
        {
            System = 0;
        }

        public uint System;

        public SortedDictionary<uint, ServerObject> Asteroids = new();

        protected virtual void Destruct()
        {
            foreach (ServerObject asteroid in Asteroids.Values)
            {
                asteroid.Kill();
            }
            Asteroids.Clear();
        }

        public void Delete() => Destruct();

        public void Update(CommonAsteroids.AsteroidMarker? marker)
        {
            if (!marker.Active)
            {
                if (Asteroids.Remove(marker.Id, out ServerObject? gone))
                {
                    gone.Kill();
                }
                return;
            }

            if (Asteroids.ContainsKey(marker.Id))
            {
                return;
            }

            StarSystem? starSystem = ServerSpace.FindStarSystem(System);
            if (starSystem == null)
            {
                return;
            }

            ServerObject? @object;
            if (marker.Mine)
            {
                AsteroidFields.AsteroidMine? mine = (AsteroidFields.AsteroidMine?)starSystem.CreateAsteroidMine(marker.ObjectId);
                mine.Initialize(((Archetype.Asteroid)mine.GetCommonObject().GetArchetype()).GetDetectRadius(), System);
                @object = mine;
            }
            else
            {
                @object = starSystem.CreateAsteroid(marker.ObjectId);
            }
            Asteroids[marker.Id] = @object!;
        }
    }

    public class Field
    {
        public Field()
        {
            CommonField = null;
            CubeSize = 250;
            System = 0;
        }

        public CommonAsteroids.AsteroidField? CommonField;

        public SortedDictionary<uint, AsteroidFields.Cube> Cubes = new();
        public int CubeSize;
        public uint System;

        protected virtual void Destruct()
        {
            if (CommonField != null)
            {
                CommonField.Release();
            }

            foreach (AsteroidFields.Cube cube in global::System.Linq.Enumerable.Reverse(Cubes.Values))
            {
                cube.Delete();
            }
            Cubes.Clear();
        }

        public void Delete() => Destruct();

        public void Load(string? file)
        {
            IniFileReader ini = new IniFileReader();
            string path = "";
            GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (!ini.Open(path))
            {
                return;
            }

            int fillDistance = 0;
            int emptyCubeFrequency = 0;
            IniFileReader.State state = new IniFileReader.State();
            ini.GetState(state);
            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("Field"))
                {
                    continue;
                }

                while (ini.ReadValue())
                {
                    if (ini.IsValue("cube_size"))
                    {
                        CubeSize = FloatToInt(ini.GetValueFloat(0));
                    }
                    else if (ini.IsValue("fill_dist"))
                    {
                        fillDistance = FloatToInt(ini.GetValueFloat(0));
                    }
                    else if (ini.IsValue("empty_cube_frequency"))
                    {
                        emptyCubeFrequency = FloatToInt(ini.GetValueFloat(0));
                    }
                }
            }

            if (CommonField != null)
            {
                ini.SetState(state);
                CommonField.Load(ini, CubeSize);
                CommonField.SetFillDistance(fillDistance);
                CommonField.SetEmptyFrequency((float)emptyCubeFrequency);
            }
        }

        public void Update()
        {
            for (CommonAsteroids.AsteroidMarker? marker = CommonField.GetChanges(); marker != null; marker = marker.Next)
            {
                if (!Cubes.TryGetValue(marker.CubeId, out AsteroidFields.Cube? cube))
                {
                    cube = new AsteroidFields.Cube();
                    Cubes.Add(marker.CubeId, cube);
                    CommonAsteroids.AsteroidCube? commonCube = CommonField.FindCube(marker.CubeId);
                    if (commonCube != null)
                    {
                        cube.System = System;
                    }
                }
                cube.Update(marker);
            }

            List<uint> empty = new();
            foreach ((uint id, AsteroidFields.Cube cube) in Cubes)
            {
                if (cube.Asteroids.Count == 0)
                {
                    cube.Delete();
                    empty.Add(id);
                }
            }
            foreach (uint id in empty)
            {
                Cubes.Remove(id);
            }
        }

        public void SetField(CommonAsteroids.AsteroidField? commonField)
        {
            CommonField = commonField;
            if (commonField != null)
            {
                commonField.AddReference();
                CubeSize = commonField.GetCubeSize();
            }
        }
    }

    internal static AsteroidFields.SystemFields AddAsteroidSystem(uint system)
    {
        if (!ServerModule.Current._asteroidSystems.TryGetValue(system, out AsteroidFields.SystemFields? asteroidSystem))
        {
            asteroidSystem = new AsteroidFields.SystemFields();
            ServerModule.Current._asteroidSystems.Add(system, asteroidSystem);
        }
        asteroidSystem.AddReference();
        return asteroidSystem;
    }

    public static void Load(uint system, string? file)
    {
        if (ServerModule.Current._asteroidSystems.TryGetValue(system, out AsteroidFields.SystemFields? loaded))
        {
            loaded.AddReference();
            return;
        }

        AsteroidFields.SystemFields asteroidSystem = AddAsteroidSystem(system);
        asteroidSystem.SetSystemId(system);
        asteroidSystem.Load(file);
    }

    public static void Unload(uint system)
    {
        if (!ServerModule.Current._asteroidSystems.TryGetValue(system, out AsteroidFields.SystemFields? asteroidSystem))
        {
            return;
        }
        if (asteroidSystem.Release() != 0)
        {
            return;
        }

        asteroidSystem.Delete();
        ServerModule.Current._asteroidSystems.Remove(system);
    }

    public static void Update(SpaceObjectDatabase? database)
    {
        if (ServerModule.Current._asteroidSystems.TryGetValue(database.GetSystem().GetId(), out AsteroidFields.SystemFields? asteroidSystem))
        {
            asteroidSystem.Update();
        }
    }

    public static void Attach(uint system)
    {
        CommonAsteroids.AsteroidSystem? commonSystem = CommonAsteroids.Find(system);
        if (commonSystem == null)
        {
            return;
        }

        commonSystem.AddReference();
        AsteroidFields.SystemFields asteroidSystem = AddAsteroidSystem(system);
        asteroidSystem.SetCommonSystem(commonSystem);
        asteroidSystem.MapAsteroidFields();
        commonSystem.Release();
    }
}
