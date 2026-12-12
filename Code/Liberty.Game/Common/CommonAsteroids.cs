using System.Collections.Generic;
using System.Globalization;

namespace Liberty.Game.Common;

public static class CommonAsteroids
{
    public enum CubeState
    {
        Unvisited = 0,
        Created = 1,
        Alive = 2,
        Expired = 3,
    }

    public class AxisRotations
    {
        public AxisRotations()
        {
            X[1] = Y[1] = Z[1] = 1.5707964f;
            X[2] = Y[2] = Z[2] = 3.1415927f;
            X[0] = Y[0] = Z[0] = 0.0f;
            X[3] = Y[3] = Z[3] = 4.712389f;
        }

        public float[] X = new float[4];
        public float[] Y = new float[4];
        public float[] Z = new float[4];
    }

    public class CubeAsteroid
    {
        public CubeAsteroid()
        {
            Position.X = 0.0f;
            Position.Y = 0.0f;
            Position.Z = 0.0f;
            AsteroidArchetype = null;
            Mine = false;
            Orientation = Matrix3.Identity;
            InstantKill = false;
        }

        protected virtual void Destruct()
        {
            if (AsteroidArchetype != null)
            {
                AsteroidArchetype.Release();
            }
        }

        public void Delete() => Destruct();

        public Archetype.Asteroid? AsteroidArchetype;
        public Vector Position;
        public Matrix3 Orientation;
        public bool Mine;
        public bool InstantKill;
    }

    public class CubeArrangement
    {
        protected virtual void Destruct()
        {
            foreach (CommonAsteroids.CubeAsteroid asteroid in Asteroids)
            {
                asteroid.Delete();
            }
            Asteroids.Clear();
        }

        public void Delete() => Destruct();

        public CommonAsteroids.CubeAsteroid AddAsteroid()
        {
            CommonAsteroids.CubeAsteroid asteroid = new();
            Asteroids.Add(asteroid);
            return asteroid;
        }

        public List<CommonAsteroids.CubeAsteroid> Asteroids = [];
        public int CubeSize;
    }

    public class AsteroidMarker
    {
        public AsteroidMarker()
        {
            CubeId = 0;
            Id = 0;
            ObjectId = 0;
            Next = null;
            Active = false;
            Mine = false;
            InstantKill = false;
        }

        protected virtual void Destruct()
        {
            if (Next != null)
            {
                Next.Delete();
            }
        }

        public void Delete() => Destruct();

        public uint CubeId;
        public uint Id;
        public uint ObjectId;
        public bool Active;
        public bool Mine;
        public bool InstantKill;
        public CommonAsteroids.AsteroidMarker? Next;
    }

    public class LootableZone
    {
        public LootableZone()
        {
            DynamicLootCountMin = 1;
            DynamicLootCountMax = 1;
            DynamicLootDifficulty = 1;
        }

        public IdString DynamicLootContainer = new();
        public IdString DynamicLootCommodity = new();
        public int DynamicLootCountMin;
        public int DynamicLootCountMax;
        public int DynamicLootDifficulty;
    }

    public class AsteroidCube
    {
        public void SetSystem(uint cubeSystem)
        {
            System = cubeSystem;
        }

        public float Time;
        public CommonAsteroids.AsteroidField? Field;
        public uint Id;
        public Matrix3 Orientation;
        public CommonAsteroids.CubeState State;
        public List<Asteroid> Asteroids = [];
        public uint System;
        public bool Empty;

        public AsteroidCube(CommonAsteroids.AsteroidField? owner)
        {
            State = CubeState.Unvisited;
            Field = owner;
        }

        protected virtual void Destruct()
        {
            foreach (Asteroid asteroid in Asteroids)
            {
                asteroid.Release();
            }
            Asteroids.Clear();
        }

        public void Delete() => Destruct();

        public void Initialize(in Vector center, uint cubeId, CommonAsteroids.CubeArrangement? arrangement, CommonAsteroids.AxisRotations rotations, float emptyFrequency)
        {
            Id = cubeId;
            Time = 0.0f;
            Orientation = Matrix3.Identity;
            Empty = !ComputeCubeOrientation(Id, ref Orientation, rotations, emptyFrequency);
            if (Empty)
            {
                return;
            }
            IdMaker? maker = IdMaker.GetInstance();
            foreach (CommonAsteroids.CubeAsteroid cubeAsteroid in arrangement!.Asteroids)
            {
                Asteroid.CreateParameters parameters = new();
                parameters.CubeId = Id;
                Vector offset = Orientation * cubeAsteroid.Position;
                if (!ComputeAsteroidId(offset, ref parameters.AsteroidId))
                {
                    continue;
                }
                string name = string.Create(CultureInfo.InvariantCulture, $"{(int)parameters.CubeId}{(int)parameters.AsteroidId}");
                parameters.Id = maker!.CreateStaticId(name);
                parameters.ObjectDatabase = null;
                parameters.OwnerPlayer = 0;
                parameters.Position = center + offset;
                parameters.Orientation = Orientation * cubeAsteroid.Orientation;
                parameters.Velocity = new Vector(0.0f, 0.0f, 0.0f);
                parameters.AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
                parameters.Mine = cubeAsteroid.Mine;
                parameters.InstantKill = cubeAsteroid.InstantKill;

                Asteroid asteroid = (Asteroid)GameObject.Alloc(GameObject.Class.Asteroid)!;
                asteroid.SetSystem(System);
                asteroid.Open(cubeAsteroid.AsteroidArchetype);
                cubeAsteroid.AsteroidArchetype!.CreateInstance(asteroid);
                asteroid.Initialize(parameters);
                Asteroids.Add(asteroid);
            }
        }

        public CommonAsteroids.AsteroidMarker? GetChanges()
        {
            if (Empty || (State != CubeState.Created && State != CubeState.Expired))
            {
                return null;
            }
            CommonAsteroids.AsteroidMarker? first = null;
            CommonAsteroids.AsteroidMarker? last = null;
            foreach (Asteroid? asteroid in Asteroids)
            {
                CommonAsteroids.AsteroidMarker marker = new();
                marker.CubeId = Id;
                marker.Id = asteroid!.GetAsteroidId();
                marker.ObjectId = asteroid.GetId();
                marker.Active = State == CubeState.Created;
                marker.Mine = asteroid.IsMine();
                marker.InstantKill = asteroid.IsInstantKill();
                if (first == null)
                {
                    first = marker;
                }
                else
                {
                    last!.Next = marker;
                }
                last = marker;
            }
            return first;
        }

        public CommonAsteroids.CubeState GetState()
        {
            return State;
        }

        public void SetState(CommonAsteroids.CubeState cubeState)
        {
            State = cubeState;
        }

        private bool ComputeAsteroidId(in Vector position, ref uint asteroidId)
        {
            int x = RoundCoordinate(position.X);
            int y = RoundCoordinate(position.Y);
            int z = RoundCoordinate(position.Z);
            uint packedX = (uint)((x < 0 ? -x : x) >> 1);
            uint packedY = (uint)((y < 0 ? -y : y) >> 1);
            uint packedZ = (uint)((z < 0 ? -z : z) >> 1);
            if (packedX > 0x1FF || packedY > 0x1FF || packedZ > 0x1FF)
            {
                return false;
            }
            if (x < 0)
            {
                packedX |= 0x200;
            }
            if (y < 0)
            {
                packedY |= 0x200;
            }
            if (z < 0)
            {
                packedZ |= 0x200;
            }
            asteroidId = (packedX << 20) | (packedY << 10) | packedZ;
            return true;
        }
    }

    public class AsteroidField
    {
        public CommonAsteroids.AxisRotations GetAxisRotations()
        {
            return Rotations;
        }

        public int GetCubeSize()
        {
            return CubeSize;
        }

        public Exclusion.AsteroidExclusionZoneManager? GetExclusionManager()
        {
            return ExclusionManager;
        }

        public void SetCubeSize(int cubeSize)
        {
            CubeSize = cubeSize;
            CubeArrangement.CubeSize = cubeSize;
        }

        public void SetFillDistance(int distance)
        {
            FillDistance = distance;
        }

        public void SetEmptyFrequency(float frequency)
        {
            EmptyFrequency = frequency;
        }

        public void SetSystem(uint fieldSystem)
        {
            System = fieldSystem;
        }

        public void SetZone(Universe.Zone? fieldZone)
        {
            Zone = fieldZone;
        }

        public CommonAsteroids.CubeArrangement CubeArrangement = new();
        public int ReferenceCount;
        public SortedDictionary<uint, CommonAsteroids.AsteroidCube> Cubes = [];
        public Universe.Zone? Zone;
        public CommonAsteroids.AsteroidMarker? Changes;
        public Exclusion.AsteroidExclusionZoneManager? ExclusionManager;
        public List<Universe.Zone> LootZones = [];
        public uint System;
        public int CubeSize;
        public int FillDistance;
        public float EmptyFrequency;
        public CommonAsteroids.AxisRotations Rotations = new();

        public AsteroidField()
        {
            Zone = null;
            CubeSize = 250;
            FillDistance = 1000;
            EmptyFrequency = 0.0f;
            ReferenceCount = 0;
            ExclusionManager = null;
            Changes = null;
        }

        protected virtual void Destruct()
        {
            foreach (CommonAsteroids.AsteroidCube cube in Cubes.Values)
            {
                cube.Delete();
            }
            Cubes.Clear();
            LootZones.Clear();
            FlushChanges();
            ExclusionManager?.Delete();
            CubeArrangement.Delete();
        }

        public void Delete() => Destruct();

        public void AddReference()
        {
            ++ReferenceCount;
        }

        public void Release()
        {
            uint count = (uint)--ReferenceCount;
            if (count == 0)
            {
                Delete();
            }
        }

        public void Load(IniFileReader ini, int size)
        {
            SetCubeSize(size);
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Cube"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("xaxis_rotation"))
                        {
                            for (int angleIndex = 0; angleIndex < 4; angleIndex++)
                            {
                                Rotations.X[angleIndex] = ini.GetValueFloat((uint)angleIndex) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.IsValue("yaxis_rotation"))
                        {
                            for (int angleIndex = 0; angleIndex < 4; angleIndex++)
                            {
                                Rotations.Y[angleIndex] = ini.GetValueFloat((uint)angleIndex) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.IsValue("zaxis_rotation"))
                        {
                            for (int angleIndex = 0; angleIndex < 4; angleIndex++)
                            {
                                Rotations.Z[angleIndex] = ini.GetValueFloat((uint)angleIndex) * MathConstants.DegreesToRadians;
                            }
                        }
                        else if (ini.IsValue("asteroid"))
                        {
                            Archetype.Asteroid? asteroidArchetype = Archetype.GetAsteroid(Archetype.GetSolarId(new IdString(ini.GetValueString(0))));
                            if (asteroidArchetype == null)
                            {
                                continue;
                            }
                            asteroidArchetype.Load();
                            if (asteroidArchetype.ClientObject != null)
                            {
                                asteroidArchetype.ClientObject.Load();
                            }

                            CommonAsteroids.CubeAsteroid asteroid = CubeArrangement.AddAsteroid();
                            asteroid.AsteroidArchetype = asteroidArchetype;

                            float x = (float)ini.GetValueNumber(1);
                            float y = (float)ini.GetValueNumber(2);
                            float z = (float)ini.GetValueNumber(3);
                            x = x < -1.0f ? -1.0f : (x > 1.0f ? 1.0f : x);
                            y = y < -1.0f ? -1.0f : (y > 1.0f ? 1.0f : y);
                            z = z < -1.0f ? -1.0f : (z > 1.0f ? 1.0f : z);
                            asteroid.Position = new Vector(x, y, z);
                            asteroid.Position *= (float)(CubeArrangement.CubeSize * 0.5);

                            Vector rotation;
                            if (ini.IsValueEmpty(4) || ini.IsValueEmpty(5) || ini.IsValueEmpty(6))
                            {
                                GameLog.Error("invalid rotation specified for an asteroid");
                                rotation = new Vector(0.0f, 0.0f, 0.0f);
                            }
                            else
                            {
                                float rotationZ = (float)ini.GetValueNumber(6);
                                float rotationY = (float)ini.GetValueNumber(5);
                                float rotationX = (float)ini.GetValueNumber(4);
                                rotation = new Vector(rotationX, rotationY, rotationZ);
                            }
                            asteroid.Orientation = Matrix3.Identity;
                            asteroid.Orientation.XRotateLeft(rotation.X * MathConstants.DegreesToRadians);
                            asteroid.Orientation.YRotateLeft(rotation.Y * MathConstants.DegreesToRadians);
                            asteroid.Orientation.ZRotateLeft(rotation.Z * MathConstants.DegreesToRadians);

                            asteroid.Mine = false;
                            asteroid.InstantKill = false;
                            if (!ini.IsValueEmpty(7))
                            {
                                string? kind = ini.GetValueString(7);
                                if (string.CompareOrdinal(kind, "mine") == 0)
                                {
                                    asteroid.Mine = true;
                                }
                                else if (string.CompareOrdinal(kind, "instant_kill") == 0)
                                {
                                    asteroid.InstantKill = true;
                                }
                            }
                        }
                    }
                }
                else if (ini.IsHeader("Exclusion Zones"))
                {
                    if (ExclusionManager == null)
                    {
                        ExclusionManager = new Exclusion.AsteroidExclusionZoneManager();
                    }
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("exclusion"))
                        {
                            string? name = ini.GetValueString();
                            Universe.Zone? excluded = Universe.GetZone(name);
                            if (excluded == null)
                            {
                                GameLog.Error($"AsteroidField linked to missing Exclusion Zone ({name}) in file named ({ini.GetFileName()})");
                            }
                            else
                            {
                                ExclusionManager.PushBack(excluded, Zone);
                            }
                        }
                        else if (ExclusionManager.Zones.Count == 0)
                        {
                            continue;
                        }
                        else if (ini.IsValue("exclude_billboards"))
                        {
                            if (FloatToInt(ini.GetValueFloat(0)) > 0)
                            {
                                ExclusionManager.Back()!.ExcludeBillboards = true;
                            }
                        }
                        else if (ini.IsValue("billboard_count"))
                        {
                            int count = FloatToInt(ini.GetValueFloat(0));
                            if (count > 0)
                            {
                                ExclusionManager.Back()!.BillboardCount = (float)count;
                            }
                        }
                        else if (ini.IsValue("exclude_dynamic_asteroids"))
                        {
                            if (FloatToInt(ini.GetValueFloat(0)) > 0)
                            {
                                Exclusion.AsteroidExclusionZone exclusion = ExclusionManager.Back()!;
                                int shape = (int)exclusion.Zone!.GetShape();
                                if (shape == ExclusionShapeSphere || shape == ExclusionShapeEllipsoid)
                                {
                                    exclusion.ExcludeDynamicAsteroids = true;
                                }
                            }
                        }
                        else if (ini.IsValue("empty_cube_frequency"))
                        {
                            float frequency = ini.GetValueFloat(0);
                            if (frequency >= 0.0f)
                            {
                                ExclusionManager.Back()!.EmptyCubeFrequency = frequency;
                            }
                        }
                    }
                }
                else if (ini.IsHeader("LootableZone"))
                {
                    CommonAsteroids.LootableZone loot = new();
                    bool dynamic = false;
                    Universe.Zone? lootZone = null;
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("dynamic_loot_container"))
                        {
                            loot.DynamicLootContainer.Id = NicknameId.Create(ini.GetValueString());
                            dynamic = true;
                        }
                        else if (ini.IsValue("dynamic_loot_commodity"))
                        {
                            loot.DynamicLootCommodity.Id = NicknameId.Create(ini.GetValueString());
                            dynamic = true;
                        }
                        else if (ini.IsValue("zone"))
                        {
                            lootZone = Universe.GetWritableZone(ini.GetValueString());
                        }
                        else if (ini.IsValue("dynamic_loot_count"))
                        {
                            int minCount = FloatToInt(ini.GetValueFloat(0));
                            int maxCount = FloatToInt(ini.GetValueFloat(1));
                            if (minCount < 1)
                            {
                                minCount = 1;
                            }
                            if (maxCount < 1)
                            {
                                maxCount = 1;
                            }
                            if (maxCount < minCount)
                            {
                                minCount = maxCount;
                            }
                            loot.DynamicLootCountMin = minCount;
                            loot.DynamicLootCountMax = maxCount;
                        }
                        else if (ini.IsValue("dynamic_loot_difficulty"))
                        {
                            int difficulty = FloatToInt(ini.GetValueFloat(0));
                            if (difficulty < 1)
                            {
                                difficulty = 1;
                            }
                            else if (difficulty > 100)
                            {
                                difficulty = 100;
                            }
                            loot.DynamicLootDifficulty = difficulty;
                        }
                    }
                    if (!dynamic)
                    {
                    }
                    else if (lootZone != null)
                    {
                        lootZone.SetLootable(loot);
                        LootZones.Add(lootZone);
                    }
                    else if (Zone != null)
                    {
                        Zone.SetLootable(loot);
                    }
                    else
                    {
                        GameLog.Error($"loot zone information attached to asteroid field ({ini.GetFileName()}) that has no zone");
                    }
                }
            }
        }

        internal void Update(float delta)
        {
            foreach (CommonAsteroids.AsteroidCube cube in Cubes.Values)
            {
                if (cube.GetState() == CubeState.Unvisited)
                {
                    cube.Time += delta;
                    cube.SetState(cube.Time > CubeExpiryTime ? CubeState.Expired : CubeState.Alive);
                }
            }
        }

        public CommonAsteroids.AsteroidMarker? GetChanges()
        {
            if (Changes != null)
            {
                return Changes;
            }
            CommonAsteroids.AsteroidMarker? last = null;
            foreach (CommonAsteroids.AsteroidCube cube in Cubes.Values)
            {
                CommonAsteroids.AsteroidMarker? list = cube.GetChanges();
                if (list == null)
                {
                    continue;
                }
                if (Changes == null)
                {
                    Changes = list;
                    last = list;
                }
                else
                {
                    while (last!.Next != null)
                    {
                        last = last.Next;
                    }
                    last.Next = list;
                }
            }
            return Changes;
        }

        public float GetImmersion(in Vector position)
        {
            if (Zone == null)
            {
                return 1.0f;
            }
            return Zone.GetImmersion(position);
        }

        public bool NearField(in Vector position)
        {
            if (Zone == null)
            {
                return true;
            }
            float range = (CubeSize + FillDistance) * 1.74f;
            Vector offset = position - Zone.GetPosition();
            float radius = Zone.GetRadius() + range;
            float distanceSquared = offset.MagnitudeSquared();
            if (distanceSquared > radius * radius)
            {
                return false;
            }
            float distance = (float)global::System.Math.Sqrt((double)distanceSquared);
            float edge = 0.0f;
            if (distance > 0.0001f)
            {
                offset *= (float)(1.0 / distance);
                edge = distance - Zone.GetEdgeDistance(offset);
            }
            return edge <= range;
        }

        public float NearFieldFraction(in Vector position, float range)
        {
            if (Zone == null)
            {
                return 1.0f;
            }
            float limit = range > 0.0f ? range : (CubeSize + FillDistance) * 1.2f;
            Vector offset = position - Zone.GetPosition();
            float radius = Zone.GetRadius() + limit;
            float distanceSquared = offset.MagnitudeSquared();
            if (distanceSquared > radius * radius)
            {
                return 0.0f;
            }
            float distance = (float)global::System.Math.Sqrt((double)distanceSquared);
            float edge = 0.0f;
            if (distance > 0.0001f)
            {
                offset *= (float)(1.0 / distance);
                edge = distance - Zone.GetEdgeDistance(offset);
            }
            if (edge <= limit)
            {
                return 1.0f - edge / limit;
            }
            return 0.0f;
        }

        public void FlushChanges()
        {
            List<uint> expired = [];
            foreach ((uint id, CommonAsteroids.AsteroidCube cube) in Cubes)
            {
                if (cube.GetState() == CubeState.Expired)
                {
                    expired.Add(id);
                }
                else
                {
                    cube.SetState(CubeState.Unvisited);
                }
            }
            foreach (uint id in expired)
            {
                Cubes[id].Delete();
                Cubes.Remove(id);
            }
            Changes?.Delete();
            Changes = null;
        }

        public void PopulateAsteroids(in Vector position, in Vector direction)
        {
            Vector cube = ClosestCubePosition(position);
            float maxDistanceSquared = (float)((GetCubeSize() * 0.99) * (GetCubeSize() * 0.99));
            int stepX = position.X > cube.X ? CubeSize : -CubeSize;
            int stepY = position.Y > cube.Y ? CubeSize : -CubeSize;
            int stepZ = position.Z > cube.Z ? CubeSize : -CubeSize;
            for (int alongZ = 0; alongZ < 2; alongZ++)
            {
                for (int alongY = 0; alongY < 2; alongY++)
                {
                    for (int alongX = 0; alongX < 2; alongX++)
                    {
                        Vector center = cube;
                        if (alongX != 0)
                        {
                            center.X += stepX;
                        }
                        if (alongY != 0)
                        {
                            center.Y += stepY;
                        }
                        if (alongZ != 0)
                        {
                            center.Z += stepZ;
                        }
                        PopulateAsteroidsInternal(position, center, maxDistanceSquared);
                    }
                }
            }
            Vector ahead = position + direction * (float)CubeSize * 1.25f;
            PopulateAsteroidsInternal(position, ClosestCubePosition(ahead), 1000000.0f);
        }

        internal void PopulateAsteroidsInternal(in Vector position, in Vector cubePosition, float maxDistanceSquared)
        {
            bool populate = true;
            float frequency = EmptyFrequency;
            if (ExclusionManager != null)
            {
                float density = -1.0f;
                populate = !ExclusionManager.IsExcluded(cubePosition, AsteroidExclusionTest, ref density);
                if (populate && density >= 0.0f)
                {
                    frequency = density;
                }
            }

            uint cubeId = ComputeCubeId(cubePosition);
            if (cubeId == 0 || !populate)
            {
                return;
            }
            if (Cubes.TryGetValue(cubeId, out CommonAsteroids.AsteroidCube? found))
            {
                CubeState state = found.GetState();
                if (state != CubeState.Created && state != CubeState.Alive && (position - cubePosition).MagnitudeSquared() < maxDistanceSquared)
                {
                    found.SetState(CubeState.Alive);
                    found.Time = 0.0f;
                }
            }
            else if ((position - cubePosition).MagnitudeSquared() < maxDistanceSquared && GetImmersion(cubePosition) != 0.0f)
            {
                CommonAsteroids.AsteroidCube cube = new(this);
                Cubes.Add(cubeId, cube);
                cube.SetState(CubeState.Created);
                cube.SetSystem(System);
                cube.Initialize(cubePosition, cubeId, CubeArrangement, Rotations, frequency);
            }
        }

        public Universe.Zone? GetLootableZone(in Vector position)
        {
            foreach (Universe.Zone lootZone in LootZones)
            {
                if (lootZone.GetImmersion(position) != 0.0f)
                {
                    return lootZone;
                }
            }
            if (Zone != null && Zone.GetLootable() != null)
            {
                return Zone;
            }
            return null;
        }

        public Vector ClosestCubePosition(in Vector position)
        {
            int x = RoundCoordinate(position.X);
            int y = RoundCoordinate(position.Y);
            int z = RoundCoordinate(position.Z);
            int half = FloatToInt((CubeSize + 1.0f) * 0.5f);
            Vector closest = default;
            closest.X = (float)ClosestCubeCoordinate(x, CubeSize, half);
            closest.Y = (float)ClosestCubeCoordinate(y, CubeSize, half);
            closest.Z = (float)ClosestCubeCoordinate(z, CubeSize, half);
            return closest;
        }

        public CommonAsteroids.AsteroidCube? FindCube(uint cubeId)
        {
            return Cubes.GetValueOrDefault(cubeId);
        }
    }

    public class AsteroidSystem
    {
        public void SetSystemId(uint id)
        {
            System = id;
        }

        public int ReferenceCount;
        public uint System;
        public List<CommonAsteroids.AsteroidField> Fields = [];
        public int FindIndex;

        public AsteroidSystem()
        {
            System = 0;
            ReferenceCount = 0;
        }

        protected virtual void Destruct()
        {
            System = 0;
            foreach (CommonAsteroids.AsteroidField field in Fields)
            {
                field.Release();
            }
            Fields.Clear();
        }

        public void Delete() => Destruct();

        public CommonAsteroids.AsteroidField? CreateField()
        {
            CommonAsteroids.AsteroidField field = new();
            Fields.Add(field);
            field.AddReference();
            field.SetSystem(System);
            return field;
        }

        public void Update(SpaceObjectDatabase? database, float delta)
        {
            foreach (CommonAsteroids.AsteroidField? field in Fields)
            {
                field!.FlushChanges();
            }

            SpaceObjectDatabase.Iterator objects = new();
            objects.List = null;
            objects.Node = null;
            objects.Types = PopulatingObjectTypes;
            SpaceObject? @object;
            while ((@object = database!.Traverse(objects)) != null)
            {
                bool inLane = false;
                @object.IsUsingTradelane(ref inLane);
                if (inLane)
                {
                    continue;
                }
                Vector position = @object.GetPosition();
                Vector direction = -@object.GetOrientation().GetK();
                int count = 0;
                foreach (CommonAsteroids.AsteroidField? field in Fields)
                {
                    if (field!.NearField(position))
                    {
                        count++;
                        field.PopulateAsteroids(position, direction);
                        if (count >= 2)
                        {
                            break;
                        }
                    }
                }
            }

            foreach (CommonAsteroids.AsteroidField? field in Fields)
            {
                field!.Update(delta);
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

        public CommonAsteroids.AsteroidField? FindFirst()
        {
            FindIndex = 0;
            return Fields.Count != 0 ? Fields[0] : null;
        }

        public CommonAsteroids.AsteroidField? FindNext()
        {
            if (FindIndex >= Fields.Count)
            {
                return null;
            }
            ++FindIndex;
            return FindIndex < Fields.Count ? Fields[FindIndex] : null;
        }
    }

    public static int ClosestCubeCoordinate(int coordinate, int cubeSize, int halfSize)
    {
        if (coordinate > 0)
        {
            return coordinate / cubeSize * cubeSize + halfSize;
        }
        return coordinate / cubeSize * cubeSize - halfSize;
    }

    public static void Load(uint system)
    {
        if (s_asteroidSystems.TryGetValue(system, out CommonAsteroids.AsteroidSystem? loaded))
        {
            loaded.AddReference();
            return;
        }
        CommonAsteroids.AsteroidSystem added = new();
        s_asteroidSystems.Add(system, added);
        added.AddReference();
        added.SetSystemId(system);
    }

    public static void Unload(uint system)
    {
        if (!s_asteroidSystems.TryGetValue(system, out CommonAsteroids.AsteroidSystem? loaded))
        {
            return;
        }
        if (loaded.Release() == 0)
        {
            loaded.Delete();
            s_asteroidSystems.Remove(system);
            return;
        }
    }

    public static void Update(SpaceObjectDatabase? database, float delta)
    {
        if (s_asteroidSystems.TryGetValue(database!.GetSystem()!.GetId(), out CommonAsteroids.AsteroidSystem? loaded))
        {
            loaded.Update(database, delta);
        }
    }

    public static CommonAsteroids.AsteroidField? CreateAsteroidField(uint system)
    {
        if (s_asteroidSystems.TryGetValue(system, out CommonAsteroids.AsteroidSystem? loaded))
        {
            return loaded.CreateField();
        }
        Load(system);
        return null;
    }

    public static CommonAsteroids.AsteroidSystem? Find(uint system)
    {
        return s_asteroidSystems.GetValueOrDefault(system);
    }

    public static bool ComputeCubeOrientation(uint cubeId, ref Matrix3 orientation, CommonAsteroids.AxisRotations rotations, float emptyFrequency)
    {
        s_cubeRandom.SetSeed(cubeId);
        for (int skip = s_cubeRandom.Next() >> 13; skip > 0; skip--)
        {
            s_cubeRandom.Next();
        }
        if (emptyFrequency >= 0.0f && s_cubeRandom.Next() / 32768.0f < emptyFrequency)
        {
            return false;
        }

        int indexX = FloatToInt(s_cubeRandom.Next() / 8192.0f);
        int indexY = FloatToInt(s_cubeRandom.Next() / 8192.0f);
        int indexZ = FloatToInt(s_cubeRandom.Next() / 8192.0f);

        float angle = rotations.X[ClampRotation(indexX)];
        float cosine = global::System.MathF.Cos(angle);
        float sine = global::System.MathF.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float previous = orientation[1, column];
            orientation[1, column] = cosine * previous - sine * orientation[2, column];
            orientation[2, column] = cosine * orientation[2, column] + previous * sine;
        }

        angle = rotations.Y[ClampRotation(indexY)];
        cosine = global::System.MathF.Cos(angle);
        sine = global::System.MathF.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float previous = orientation[0, column];
            orientation[0, column] = cosine * previous + sine * orientation[2, column];
            orientation[2, column] = cosine * orientation[2, column] - previous * sine;
        }

        angle = rotations.Z[ClampRotation(indexZ)];
        cosine = global::System.MathF.Cos(angle);
        sine = global::System.MathF.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float previous = orientation[0, column];
            orientation[0, column] = cosine * previous - sine * orientation[1, column];
            orientation[1, column] = cosine * orientation[1, column] + previous * sine;
        }
        return true;
    }

    public static uint ComputeCubeId(in Vector position)
    {
        int x = RoundCoordinate(position.X);
        int y = RoundCoordinate(position.Y);
        int z = RoundCoordinate(position.Z);
        uint cubeX = (uint)((x < 0 ? -x : x) >> 7);
        uint cubeY = (uint)((y < 0 ? -y : y) >> 7);
        uint cubeZ = (uint)((z < 0 ? -z : z) >> 7);
        if (cubeX > 0x3FF || cubeY > 0x1FF || cubeZ > 0x3FF)
        {
            return 0;
        }
        if (x < 0)
        {
            cubeX |= 0x400;
        }
        if (z < 0)
        {
            cubeZ |= 0x400;
        }
        if (y < 0)
        {
            cubeY |= 0x200;
        }
        return (cubeX << 21) | (cubeZ << 10) | cubeY;
    }

    internal static Dictionary<uint, CommonAsteroids.AsteroidSystem> s_asteroidSystems = [];

    internal class CubeRandom
    {
        public void SetSeed(uint newSeed)
        {
            Seed = newSeed;
        }

        public int Next()
        {
            Seed = Seed * 214013u + 2531011u;
            return (int)((Seed >> 16) & 0x7FFF);
        }

        public uint Seed = 0;
    }

    internal static CommonAsteroids.CubeRandom s_cubeRandom = new();

    internal const ObjectType PopulatingObjectTypes = ObjectType.Ships;

    internal const float CubeExpiryTime = 3.0f;

    internal const Exclusion.ExcludeObjectType AsteroidExclusionTest = Exclusion.ExcludeObjectType.Asteroids;

    internal const int ExclusionShapeSphere = 1;

    internal const int ExclusionShapeEllipsoid = 2;

    internal static int ClampRotation(int index)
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

    internal static int RoundCoordinate(float coordinate)
    {
        return FloatToInt(coordinate > 0.0f ? coordinate + 0.1f : coordinate - 0.1f);
    }
}
