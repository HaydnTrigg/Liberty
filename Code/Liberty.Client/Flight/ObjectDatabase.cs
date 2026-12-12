using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

internal static class ObjectDatabase
{
    internal const float LargeRadius = 200.0f;
    internal const float SolarUpdateRange = 10000.0f;
    internal const ObjectType SpatialTypes = ObjectType.Solars;
    internal static ObjectList[] s_lists = Arrays.New<ObjectList>((int)ObjectKind.Object + 1);
    internal static readonly int[] s_kindOrder = new int[]
    {
        (int)ObjectKind.Ship, (int)ObjectKind.Beam, (int)ObjectKind.Guided, (int)ObjectKind.Mine, (int)ObjectKind.Countermeasure, (int)ObjectKind.Solar, (int)ObjectKind.Object, (int)ObjectKind.Loot,
        (int)ObjectKind.Asteroid, (int)ObjectKind.DynamicAsteroid
    };

    public class TraversedKind
    {
        public ObjectType Types;
        public int Kind;
    }

    internal static readonly TraversedKind[] s_traverseOrder = new TraversedKind[]
    {
        new() { Types = ObjectType.Ships, Kind = (int)ObjectKind.Ship },
        new() { Types = ObjectType.Solars, Kind = (int)ObjectKind.Solar },
        new() { Types = ObjectType.Loot, Kind = (int)ObjectKind.Loot },
        new() { Types = ObjectType.Asteroid, Kind = (int)ObjectKind.Asteroid },
        new() { Types = ObjectType.DynamicAsteroid, Kind = (int)ObjectKind.DynamicAsteroid },
        new() { Types = ObjectType.Guided, Kind = (int)ObjectKind.Guided },
        new() { Types = ObjectType.Mine, Kind = (int)ObjectKind.Mine },
        new() { Types = ObjectType.Countermeasure, Kind = (int)ObjectKind.Countermeasure },
        new() { Types = ObjectType.Bullet, Kind = (int)ObjectKind.Beam },
    };

    internal static ObjectList? GetList(int kind)
    {
        return kind >= (int)ObjectKind.Ship && kind <= (int)ObjectKind.Object ? s_lists[kind] : null;
    }

    internal static List<ClientGameObject> s_largeObjects = [];
    internal static SpatialPartition? s_spatialIndex;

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

    internal static ClientGameObject? FindOfKind(uint id, int kind)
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

    internal static ClientGameObject? FindOfReputation(uint reputation, int kind)
    {
        for (ClientGameObject? @object = First(kind); @object != null; @object = @object.Next)
        {
            if ((uint)EquippedObject.Cast(@object.Link.CommonObject)!.Vibe == reputation)
            {
                return @object;
            }
        }
        return null;
    }

    internal static ClientGameObject? FindOfCommonObject(GameObject? commonObject, int kind)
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

    public static bool IsLarge(ClientGameObject? @object)
    {
        if (!(@object.Link.CommonObject.GetRadius() > ObjectDatabase.LargeRadius))
        {
            return false;
        }
        ObjectType type = ObjectType.None;
        @object.QueryObjectType(ref type);
        return (type & ObjectType.TradelaneRing) == 0;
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
        for (ClientGameObject? @object = First((int)ObjectKind.Beam); @object != null; @object = @object.Next)
        {
            Beam.Cast(@object)!.Move(delta);
        }
    }

    public static void Add(ClientGameObject? @object, bool remote)
    {
        if (@object.Kind == (int)ObjectKind.Solar)
        {
            if (IsLarge(@object))
            {
                ObjectDatabase.s_largeObjects.Add(@object);
            }
            ObjectDatabase.s_lists[(int)ObjectKind.Solar].Add(@object);
            SimpleObject? simple = SimpleObject.Cast(@object);
            if (ObjectDatabase.s_spatialIndex != null && (simple.Type & ObjectDatabase.SpatialTypes) != 0)
            {
                ObjectDatabase.s_spatialIndex.Add(new SpatialPartition.Entry(@object, simple.GetPosition(), simple.GetRadius()));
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
            SpatialPartition.Free(ObjectDatabase.s_spatialIndex);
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
            ObjectDatabase.s_spatialIndex = SpatialPartition.Create("BSP");
            if (ObjectDatabase.s_spatialIndex == null)
            {
                return;
            }
        }

        List<SpatialPartition.Entry> entries = new(solars.Count);
        ClientGameObject? @object = null;
        while (solars.Next(ref @object) != null)
        {
            ObjectType type = ObjectType.None;
            if (@object.QueryObjectType(ref type) == 0 && (type & ObjectDatabase.SpatialTypes) != 0)
            {
                entries.Add(new SpatialPartition.Entry(@object, @object.Link.CommonObject.GetPosition(), @object.Link.CommonObject.GetRadius()));
            }
        }
        ObjectDatabase.s_spatialIndex.Build(CollectionsMarshal.AsSpan(entries), (uint)entries.Count);
    }

    public static ClientGameObject? First(int kind)
    {
        ObjectList? list = ObjectDatabase.GetList(kind);
        return list != null ? list.Head : null;
    }

    public static void Remove(ClientGameObject? @object)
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

        if (@object.Kind == (int)ObjectKind.Solar)
        {
            ObjectDatabase.s_largeObjects.Remove(@object);

            ObjectType type = ObjectType.None;
            if (ObjectDatabase.s_spatialIndex != null && @object.QueryObjectType(ref type) == 0 && (type & ObjectDatabase.SpatialTypes) != 0)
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

        foreach (int kind in ObjectDatabase.s_kindOrder)
        {
            if (kind == (int)ObjectKind.Solar)
            {
                ObjectDatabase.s_largeObjects.Clear();
            }
            ObjectDatabase.s_lists[kind].RemoveAll(keep, true);
        }
        ReleaseSpatialIndex();
    }

    public static void Update(float delta)
    {
        foreach (int kind in ObjectDatabase.s_kindOrder)
        {
            if (kind != (int)ObjectKind.Solar)
            {
                ObjectDatabase.s_lists[kind].Update(delta);
                continue;
            }

            if (ObjectDatabase.s_spatialIndex == null)
            {
                continue;
            }

            SpatialPartition.QueryResult result = new();
            ObjectDatabase.s_spatialIndex.Query(new Geometry.Sphere(EngineCamera.GetCurrent()!.Position, ObjectDatabase.SolarUpdateRange), result);
            for (uint solarIndex = 0; solarIndex < result.Count; solarIndex++)
            {
                SpaceObject? @object = (SpaceObject?)result[solarIndex];
                ObjectType type = ObjectType.None;
                bool selected = !(@object.GetCommonObject().GetRadius() > ObjectDatabase.LargeRadius);
                if (!selected)
                {
                    @object.QueryObjectType(ref type);
                    selected = (type & ObjectType.TradelaneRing) != 0;
                }
                if (selected)
                {
                    if (@object is ClientGameObject gameObject)
                    {
                        gameObject.Update(delta);
                    }
                }
            }

            foreach (ClientGameObject? large in ObjectDatabase.s_largeObjects)
            {
                large.Update(delta);
            }
        }
    }

    public static void RemoveGone()
    {
        foreach (int kind in ObjectDatabase.s_kindOrder)
        {
            ObjectDatabase.s_lists[kind].RemoveGone();
        }
    }

    public static void UpdateRemote(float delta)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        foreach (ObjectDatabase.RemoteObject? remote in ObjectDatabase.s_remoteObjects)
        {
            Ship? ship = remote.Ship;
            remote.Time += delta;
            remote.Simulation.Advance(delta);
            ref readonly Vector position = ref ship.GetPosition();
            Quaternion orientation = new Quaternion(ship.GetOrientation());

            if (remote.Simulation.CheckForSync(EngineCamera.GetCurrent()!.Position, position, orientation))
            {
                ObjectUpdateInfo update = new();
                update.ObjectId = ship.Id;
                update.Direction = orientation;
                update.Position = ship.GetPosition();
                update.Timestamp = remote.Time;
                update.Throttle = ship.GetThrottle();
                update.State = (sbyte)ship.OwnBehavior.ToInt();
                ClientMain.Server.UpdateObject(update, Player.ClientId);
                remote.Simulation.RemoteUpdate(ship.GetPosition(), orientation, update.Timestamp);
            }
        }
    }

    public static ClientGameObject? FindById(uint id, int kind)
    {
        if (NicknameId.IsNull(id))
        {
            return null;
        }
        if (kind != (int)ObjectKind.Any)
        {
            return ObjectDatabase.FindOfKind(id, kind);
        }

        global::System.ReadOnlySpan<int> kinds = [(int)ObjectKind.Ship, (int)ObjectKind.Guided, (int)ObjectKind.Mine, (int)ObjectKind.Countermeasure, (int)ObjectKind.Loot, (int)ObjectKind.Solar];
        foreach (int listKind in kinds)
        {
            if (ObjectDatabase.FindOfKind(id, listKind) is ClientGameObject found)
            {
                return found;
            }
        }
        return null;
    }

    public static ClientGameObject? FindByReputation(uint id, int kind)
    {
        if (NicknameId.IsNull(id))
        {
            return null;
        }
        if (kind != (int)ObjectKind.Any)
        {
            return ObjectDatabase.FindOfKind(id, kind);
        }

        ClientGameObject? found = ObjectDatabase.FindOfReputation(id, (int)ObjectKind.Ship);
        return found != null ? found : ObjectDatabase.FindOfReputation(id, (int)ObjectKind.Solar);
    }

    public static ClientGameObject? Find(GameObject? @object)
    {
        switch (@object.ObjectClass)
        {
            case GameObject.Class.Guided:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Guided);
            case GameObject.Class.Beam:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Beam);
            case GameObject.Class.Mine:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Mine);
            case GameObject.Class.Countermeasure:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Countermeasure);
            case GameObject.Class.ObjectMask:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Object);
            case GameObject.Class.Solar:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Solar);
            case GameObject.Class.Loot:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Loot);
            case GameObject.Class.Ship:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Ship);
            case GameObject.Class.Asteroid:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.Asteroid);
            case GameObject.Class.DynamicAsteroid:
                return ObjectDatabase.FindOfCommonObject(@object, (int)ObjectKind.DynamicAsteroid);
            default:
                return null;
        }
    }

    public static SpaceObjectDatabase? Instance = ObjectDatabase.s_database;
}
