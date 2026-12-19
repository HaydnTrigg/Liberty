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
    internal static readonly ObjectList[] s_lists = Arrays.New<ObjectList>((int)ObjectKind.Object + 1);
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

    internal static ObjectList? GetList(ObjectKind kind) => kind >= ObjectKind.Ship && kind <= ObjectKind.Object ? s_lists[(int)kind] : null;

    internal static readonly List<ClientGameObject> s_largeObjects = [];
    internal static SpatialPartition<SpaceObject>? s_spatialIndex;

    internal static ClientGameObject? FindOfKind(ObjectId id, ObjectKind kind) => GetList(kind)?.Find(id);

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

    internal static readonly ObjectDatabaseView s_database = new();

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

    public static void Add(ClientGameObject @object)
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
        if (@object is ClientShip clientShip)
        {
            clientShip.Remote = null;
        }

        if (ObjectDatabase.GetList(@object.Kind) is not { } list)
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

    public static void RemoveAll(List<ClientGameObject>? keep)
    {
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
            ObjectDatabase.s_spatialIndex.Query(new Geometry.Sphere(Require(EngineCamera.Current).Position, ObjectDatabase.SolarUpdateRange), result);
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

        for (ClientGameObject? @object = First(ObjectKind.Ship); @object != null; @object = @object.Next)
        {
            if (@object is not ClientShip { Remote: { } remote } clientShip)
            {
                continue;
            }
            Ship ship = clientShip.CommonShip();
            remote.Time += delta;
            remote.Simulation.Advance(delta);
            ref readonly Vector position = ref ship.GetPosition();
            Quaternion orientation = new Quaternion(ship.GetOrientation());

            if (remote.Simulation.CheckForSync(Require(EngineCamera.Current).Position, position, orientation))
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

        foreach (ObjectKind listKind in AnyKinds)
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

    private static ReadOnlySpan<ObjectKind> AnyKinds => [ObjectKind.Ship, ObjectKind.Guided, ObjectKind.Mine, ObjectKind.Countermeasure, ObjectKind.Loot, ObjectKind.Solar];

    public static ClientGameObject? Find(GameObject? @object)
    {
        ArgumentNullException.ThrowIfNull(@object);
        return @object.ClientWrapper is ClientGameObject wrapper && wrapper.List != null ? wrapper : null;
    }

    public static ClientGameObject? Find(GameObject? @object, ObjectKind kind) =>
        @object?.ClientWrapper is ClientGameObject { List: not null } wrapper && wrapper.ListedId.IsValid &&
            (kind == ObjectKind.Any ? AnyKinds.Contains(wrapper.Kind) : wrapper.Kind == kind) ? wrapper : null;

    public static ClientGameObject? Find(ReadOnlySpaceObject? @object, ObjectKind kind) => Find(@object?.GetCommonObject(), kind);

    public static readonly SpaceObjectDatabase Instance = ObjectDatabase.s_database;
}
