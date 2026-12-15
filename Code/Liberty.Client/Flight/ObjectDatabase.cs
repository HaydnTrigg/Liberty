using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

internal static class ObjectDatabase
{
    internal const float LargeRadius = 200.0f;
    internal const float SolarUpdateRange = 10000.0f;
    internal static ObjectList[] s_lists = Arrays.New<ObjectList>((int)ObjectKind.Object + 1);
    internal static readonly ObjectKind[] s_kindOrder = new ObjectKind[]
    {
        ObjectKind.Ship, ObjectKind.Beam, ObjectKind.Guided, ObjectKind.Mine, ObjectKind.Countermeasure, ObjectKind.Solar, ObjectKind.Object, ObjectKind.Loot,
        ObjectKind.Asteroid, ObjectKind.DynamicAsteroid
    };

    public class TraversedKind
    {
        public ObjectTypeSet Types;
        public ObjectKind Kind;
    }

    internal static readonly TraversedKind[] s_traverseOrder = new TraversedKind[]
    {
        new() { Types = ObjectTypeSet.Ships, Kind = ObjectKind.Ship },
        new() { Types = ObjectTypeSet.Solars, Kind = ObjectKind.Solar },
        new() { Types = [ObjectType.Loot], Kind = ObjectKind.Loot },
        new() { Types = [ObjectType.Asteroid], Kind = ObjectKind.Asteroid },
        new() { Types = [ObjectType.DynamicAsteroid], Kind = ObjectKind.DynamicAsteroid },
        new() { Types = [ObjectType.Guided], Kind = ObjectKind.Guided },
        new() { Types = [ObjectType.Mine], Kind = ObjectKind.Mine },
        new() { Types = [ObjectType.Countermeasure], Kind = ObjectKind.Countermeasure },
        new() { Types = [ObjectType.Bullet], Kind = ObjectKind.Beam },
    };

    internal static ObjectList? GetList(ObjectKind kind)
    {
        return kind >= ObjectKind.Ship && kind <= ObjectKind.Object ? s_lists[(int)kind] : null;
    }

    internal static List<ClientGameObject> s_largeObjects = [];
    internal static SpatialPartition<SpaceObject>? s_spatialIndex;

    public class RemoteObject
    {
        public double Time;
        public Ship? Ship;

        public IRemotePhysicsSimulation Simulation = new RemotePhysicsSimulationState();

        protected virtual void Destruct()
        {
            Simulation.SimulationState.Delete();
        }

        public void Delete() => Destruct();
    }

    internal static List<RemoteObject> s_remoteObjects = [];

    internal static ClientGameObject? FindOfKind(ObjectId id, ObjectKind kind)
    {
        for (ClientGameObject? @object = First(kind); @object != null; @object = @object.Next)
        {
            if (@object.GetId() == id)
            {
                return @object;
            }
        }
        return null;
    }

    internal static ClientGameObject? FindOfReputation(uint reputation, ObjectKind kind)
    {
        for (ClientGameObject? @object = First(kind); @object != null; @object = @object.Next)
        {
            if ((uint)@object.RequireCommonObject<EquippedObject>().Vibe == reputation)
            {
                return @object;
            }
        }
        return null;
    }

    internal static ClientGameObject? FindOfCommonObject(GameObject? commonObject, ObjectKind kind)
    {
        for (ClientGameObject? @object = First(kind); @object != null; @object = @object.Next)
        {
            if (@object.Link.CommonObject == commonObject)
            {
                return @object;
            }
        }
        return null;
    }

    internal static ObjectDatabaseView s_database = new();

    public static bool IsLarge(ClientGameObject @object)
    {
        if (!(@object.RequireCommonObject<GameObject>().GetRadius() > ObjectDatabase.LargeRadius))
        {
            return false;
        }
        ObjectType type = ObjectType.None;
        @object.QueryObjectType(ref type);
        return type != ObjectType.TradelaneRing;
    }

    public static bool IsLargeObject(ClientGameObject? @object)
    {
        LargeObjects objects = new();
        for (ClientGameObject? large = objects.First(); large != null; large = objects.Next())
        {
            if (large == @object)
            {
                return true;
            }
        }
        return false;
    }

    public static void MoveBeams(float delta)
    {
        for (ClientGameObject? @object = First(ObjectKind.Beam); @object != null; @object = @object.Next)
        {
            @object.RequireCommonObject<Beam>().Move(delta);
        }
    }

    public static void Add(ClientGameObject @object, bool remote)
    {
        if (@object.Kind == ObjectKind.Solar)
        {
            if (IsLarge(@object))
            {
                ObjectDatabase.s_largeObjects.Add(@object);
            }
            ObjectDatabase.s_lists[(int)ObjectKind.Solar].Add(@object);
            if (ObjectDatabase.s_spatialIndex != null)
            {
                SimpleObject simple = @object.RequireCommonObject<SimpleObject>();
                if (simple.Type.IsSolar)
                {
                    ObjectDatabase.s_spatialIndex.Add(new SpatialPartition<SpaceObject>.Entry(@object, simple.GetPosition(), simple.GetRadius()));
                }
            }
        }
        else if (ObjectDatabase.GetList(@object.Kind) is ObjectList list)
        {
            list.Add(@object);
        }

        if (remote)
        {
            ObjectDatabase.RemoteObject entry = new ObjectDatabase.RemoteObject();
            entry.Ship = Ship.Cast(@object);
            entry.Time = 0.0;
            ObjectDatabase.s_remoteObjects.Add(entry);
        }
    }

    public static void ReleaseSpatialIndex()
    {
        if (ObjectDatabase.s_spatialIndex != null)
        {
            SpatialPartition<SpaceObject>.Free(ObjectDatabase.s_spatialIndex);
            ObjectDatabase.s_spatialIndex = null;
        }
    }

    public static void BuildSpatialIndex()
    {
        if (ObjectDatabase.s_spatialIndex != null)
        {
            ObjectDatabase.s_spatialIndex.Clear();
        }

        ObjectList solars = ObjectDatabase.s_lists[(int)ObjectKind.Solar];
        if (solars.Count <= 0)
        {
            return;
        }

        if (ObjectDatabase.s_spatialIndex == null)
        {
            ObjectDatabase.s_spatialIndex = SpatialPartition<SpaceObject>.Create("BSP");
            if (ObjectDatabase.s_spatialIndex == null)
            {
                return;
            }
        }

        List<SpatialPartition<SpaceObject>.Entry> entries = new(solars.Count);
        ClientGameObject? walker = null;
        while (solars.Next(ref walker) is ClientGameObject @object)
        {
            ObjectType type = ObjectType.None;
            if (@object.QueryObjectType(ref type) == ObjectResult.Ok && type.IsSolar)
            {
                GameObject common = @object.RequireCommonObject<GameObject>();
                entries.Add(new SpatialPartition<SpaceObject>.Entry(@object, common.GetPosition(), common.GetRadius()));
            }
        }
        ObjectDatabase.s_spatialIndex.Build(CollectionsMarshal.AsSpan(entries), (uint)entries.Count);
    }

    public static ClientGameObject? First(ObjectKind kind)
    {
        ObjectList? list = ObjectDatabase.GetList(kind);
        return list != null ? list.Head : null;
    }

    public static void Remove(ClientGameObject @object)
    {
        Ship? ship = Ship.Cast(@object);
        for (int remoteIndex = 0; remoteIndex < ObjectDatabase.s_remoteObjects.Count; remoteIndex++)
        {
            if (ObjectDatabase.s_remoteObjects[remoteIndex].Ship == ship)
            {
                ObjectDatabase.s_remoteObjects[remoteIndex].Delete();
                ObjectDatabase.s_remoteObjects.RemoveAt(remoteIndex);
                break;
            }
        }

        ObjectList? list = ObjectDatabase.GetList(@object.Kind);
        if (list == null)
        {
            return;
        }
        list.Remove(@object);

        if (@object.Kind == ObjectKind.Solar)
        {
            ObjectDatabase.s_largeObjects.Remove(@object);

            ObjectType type = ObjectType.None;
            if (ObjectDatabase.s_spatialIndex != null && @object.QueryObjectType(ref type) == ObjectResult.Ok && type.IsSolar)
            {
                ObjectDatabase.s_spatialIndex.Remove(@object);
            }
        }
    }

    public static void RemoveAll(MetaList<ClientGameObject>? keep)
    {
        for (int remoteIndex = 0; remoteIndex < ObjectDatabase.s_remoteObjects.Count;)
        {
            ObjectDatabase.RemoteObject remote = ObjectDatabase.s_remoteObjects[remoteIndex];
            bool kept = false;
            if (keep != null)
            {
                MetaNode<ClientGameObject>? node = null;
                while (keep.Traverse(ref node))
                {
                    if (Ship.Cast(node.Data) == remote.Ship)
                    {
                        kept = true;
                        break;
                    }
                }
            }
            if (!kept)
            {
                remote.Delete();
                ObjectDatabase.s_remoteObjects.RemoveAt(remoteIndex);
            }
            else
            {
                remoteIndex++;
            }
        }

        foreach (ObjectKind kind in ObjectDatabase.s_kindOrder)
        {
            if (kind == ObjectKind.Solar)
            {
                ObjectDatabase.s_largeObjects.Clear();
            }
            ObjectDatabase.s_lists[(int)kind].RemoveAll(keep, true);
        }
        ReleaseSpatialIndex();
    }

    public static void Update(float delta)
    {
        foreach (ObjectKind kind in ObjectDatabase.s_kindOrder)
        {
            if (kind != ObjectKind.Solar)
            {
                ObjectDatabase.s_lists[(int)kind].Update(delta);
                continue;
            }

            if (ObjectDatabase.s_spatialIndex == null)
            {
                continue;
            }

            SpatialPartition<SpaceObject>.QueryResult result = new();
            ObjectDatabase.s_spatialIndex.Query(new Geometry.Sphere(Require(EngineCamera.GetCurrent()).Position, ObjectDatabase.SolarUpdateRange), result);
            for (uint solarIndex = 0; solarIndex < result.Count; solarIndex++)
            {
                SpaceObject @object = result.Require(solarIndex);
                ObjectType type = ObjectType.None;
                bool selected = !(@object.RequireCommonObject<GameObject>().GetRadius() > ObjectDatabase.LargeRadius);
                if (!selected)
                {
                    @object.QueryObjectType(ref type);
                    selected = type == ObjectType.TradelaneRing;
                }
                if (selected)
                {
                    if (@object is ClientGameObject gameObject)
                    {
                        gameObject.Update(delta);
                    }
                }
            }

            foreach (ClientGameObject large in ObjectDatabase.s_largeObjects)
            {
                large.Update(delta);
            }
        }
    }

    public static void RemoveGone()
    {
        foreach (ObjectKind kind in ObjectDatabase.s_kindOrder)
        {
            ObjectDatabase.s_lists[(int)kind].RemoveGone();
        }
    }

    public static void UpdateRemote(float delta)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        foreach (ObjectDatabase.RemoteObject remote in ObjectDatabase.s_remoteObjects)
        {
            Ship ship = Require(remote.Ship);
            remote.Time += delta;
            remote.Simulation.Advance(delta);
            ref readonly Vector position = ref ship.GetPosition();
            Quaternion orientation = new Quaternion(ship.GetOrientation());

            if (remote.Simulation.CheckForSync(Require(EngineCamera.GetCurrent()).Position, position, orientation))
            {
                ObjectUpdateInfo update = new();
                update.ObjectId = ship.Id;
                update.Direction = orientation;
                update.Position = ship.GetPosition();
                update.Timestamp = remote.Time;
                update.Throttle = ship.GetThrottle();
                update.State = ship.OwnBehavior;
                ClientMain.Server.UpdateObject(update, Player.ClientId);
                remote.Simulation.RemoteUpdate(ship.GetPosition(), orientation, update.Timestamp);
            }
        }
    }

    public static ClientGameObject? FindById(ObjectId id, ObjectKind kind)
    {
        if (!id.IsValid)
        {
            return null;
        }
        if (kind != ObjectKind.Any)
        {
            return ObjectDatabase.FindOfKind(id, kind);
        }

        global::System.ReadOnlySpan<ObjectKind> kinds = [ObjectKind.Ship, ObjectKind.Guided, ObjectKind.Mine, ObjectKind.Countermeasure, ObjectKind.Loot, ObjectKind.Solar];
        foreach (ObjectKind listKind in kinds)
        {
            if (ObjectDatabase.FindOfKind(id, listKind) is ClientGameObject found)
            {
                return found;
            }
        }
        return null;
    }

    public static ClientGameObject? FindByReputation(uint id, ObjectKind kind)
    {
        if (NicknameId.IsNull(id))
        {
            return null;
        }
        if (kind != ObjectKind.Any)
        {
            return ObjectDatabase.FindOfKind(new ObjectId(id), kind);
        }

        ClientGameObject? found = ObjectDatabase.FindOfReputation(id, ObjectKind.Ship);
        return found != null ? found : ObjectDatabase.FindOfReputation(id, ObjectKind.Solar);
    }

    public static ClientGameObject? Find(GameObject? @object)
    {
        ArgumentNullException.ThrowIfNull(@object);
        switch (@object.ObjectClass)
        {
            case GameObject.Class.Guided:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Guided);
            case GameObject.Class.Beam:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Beam);
            case GameObject.Class.Mine:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Mine);
            case GameObject.Class.Countermeasure:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Countermeasure);
            case GameObject.Class.Object:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Object);
            case GameObject.Class.Solar:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Solar);
            case GameObject.Class.Loot:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Loot);
            case GameObject.Class.Ship:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Ship);
            case GameObject.Class.Asteroid:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.Asteroid);
            case GameObject.Class.DynamicAsteroid:
                return ObjectDatabase.FindOfCommonObject(@object, ObjectKind.DynamicAsteroid);
            default:
                return null;
        }
    }

    public static SpaceObjectDatabase Instance = ObjectDatabase.s_database;
}
