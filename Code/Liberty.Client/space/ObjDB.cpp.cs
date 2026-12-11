
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace Liberty.Client;
using static Liberty.Client.ObjDB_cpp;

public static partial class Object
{
    public partial class IObjDBImpl : IObjDB
    {
        public override IObjRW? find_object(uint id)
        {
            return ObjDB_FindByID(id, (int)OBJDB_ANY);
        }

        public override Universe.ISystem? get_system()
        {
            return StarSys_GetCurrentSystem();
        }

        public override ISpatialPartition? get_spatial(ObjectType types)
        {
            return (types & SPATIAL_TYPES) != 0 ? spatial : null;
        }
    }
}

public static partial class Object
{
    public partial class IObjDBImpl
    {
        public static IObjRW? next_in(ObjectType types, ObjectList objects, ref object? node, ref object? list)
        {
            if (list != null && list != (object)objects)
            {
                return null;
            }

            GameObject? cursor = (GameObject?)node;
            GameObject? @object;
            while ((@object = objects.next(ref cursor)) != null)
            {
                if ((CSimple.cast(@object.CBase_state.cobj)!.type & types) != 0)
                {
                    break;
                }
            }
            if (@object != null)
            {
                node = cursor;
                list = objects;
            }
            else
            {
                node = null;
                list = null;
            }
            return @object;
        }

        public override IObjRW? traverse(IObjDB.Iterator it)
        {
            IObjRW? @object = null;
            foreach (TraverseList entry in TRAVERSE_ORDER)
            {
                if ((it.types & entry.types) != 0 && @object == null)
                {
                    @object = next_in(it.types, lists[entry.kind], ref it.node, ref it.list);
                }
            }
            return @object;
        }
    }
}

public partial class ObjDB_LargeObjects
{
    public GameObject? first()
    {
        index = 0;
        return index < largeObjects.Count ? largeObjects[index] : null;
    }

    public GameObject? next()
    {
        ++index;
        return index < largeObjects.Count ? largeObjects[index] : null;
    }
}

public static partial class Globals
{

    public static bool ObjDB_IsLarge(GameObject? @object)
    {
        if (!(@object.CBase_state.cobj.get_radius() > LARGE_RADIUS))
        {
            return false;
        }
        ObjectType type = OBJ_NONE;
        @object.get_type(ref type);
        return (type & OBJ_TRADELANE_RING) == 0;
    }

    public static bool ObjDB_IsLargeObject(GameObject? @object)
    {
        ObjDB_LargeObjects objects = new();
        for (GameObject? large = objects.first(); large != null; large = objects.next())
        {
            if (large == @object)
            {
                return true;
            }
        }
        return false;
    }

    public static void ObjDB_MoveBeams(float dt)
    {
        for (GameObject? @object = ObjDB_First((int)OBJDB_BEAM); @object != null; @object = @object.next)
        {
            CBeam.cast(@object)!.move(dt);
        }
    }

    public static void ObjDB_Add(GameObject? @object, bool remote)
    {
        if (@object.kind == (int)OBJDB_SOLAR)
        {
            if (ObjDB_IsLarge(@object))
            {
                largeObjects.Add(@object);
            }
            lists[(int)OBJDB_SOLAR].add(@object);
            CSimple? simple = CSimple.cast(@object);
            if (spatial != null && (simple.type & SPATIAL_TYPES) != 0)
            {
                spatial.add(new ISpatialPartition.Entry(@object, simple.get_position(), simple.get_radius()));
            }
        }
        else if (GetList(@object.kind) is ObjectList list)
        {
            list.add(@object);
        }

        if (remote)
        {
            RemoteObject entry = new RemoteObject();
            entry.ship = CShip.cast(@object);
            entry.time = 0.0;
            remoteObjects.Add(entry);
        }
    }

    public static void ObjDB_FreeSpatial()
    {
        if (spatial != null)
        {
            FreeSpatial(spatial);
            spatial = null;
        }
    }

    public static void ObjDB_BuildSpatial()
    {
        if (spatial != null)
        {
            spatial.clear();
        }

        ObjectList solars = lists[(int)OBJDB_SOLAR];
        if (solars.count <= 0)
        {
            return;
        }

        if (spatial == null)
        {
            spatial = NewSpatial("BSP");
            if (spatial == null)
            {
                return;
            }
        }

        List<ISpatialPartition.Entry> entries = new(solars.count);
        GameObject? @object = null;
        while (solars.next(ref @object) != null)
        {
            ObjectType type = OBJ_NONE;
            if (@object.get_type(ref type) == 0 && (type & SPATIAL_TYPES) != 0)
            {
                entries.Add(new ISpatialPartition.Entry(@object, @object.CBase_state.cobj.get_position(), @object.CBase_state.cobj.get_radius()));
            }
        }
        spatial.build(CollectionsMarshal.AsSpan(entries), (uint)entries.Count);
    }

    public static GameObject? ObjDB_First(int kind)
    {
        ObjectList? list = GetList(kind);
        return list != null ? list.head : null;
    }

    public static void ObjDB_Remove(GameObject? @object)
    {
        CShip? ship = CShip.cast(@object);
        for (int i = 0; i < remoteObjects.Count; i++)
        {
            if (remoteObjects[i].ship == ship)
            {
                remoteObjects[i].Delete();
                remoteObjects.RemoveAt(i);
                break;
            }
        }

        ObjectList? list = GetList(@object.kind);
        if (list == null)
        {
            return;
        }
        list.remove(@object);

        if (@object.kind == (int)OBJDB_SOLAR)
        {
            largeObjects.Remove(@object);

            ObjectType type = OBJ_NONE;
            if (spatial != null && @object.get_type(ref type) == 0 && (type & SPATIAL_TYPES) != 0)
            {
                spatial.remove(@object);
            }
        }
    }

    public static void ObjDB_RemoveAll(MetaList<GameObject>? keep)
    {
        for (int i = 0; i < remoteObjects.Count;)
        {
            RemoteObject remote = remoteObjects[i];
            bool kept = false;
            if (keep != null)
            {
                MetaNode<GameObject>? node = null;
                while (keep.traverse(ref node))
                {
                    if (CShip.cast(node.data) == remote.ship)
                    {
                        kept = true;
                        break;
                    }
                }
            }
            if (!kept)
            {
                remote.Delete();
                remoteObjects.RemoveAt(i);
            }
            else
            {
                i++;
            }
        }

        foreach (int kind in KIND_ORDER)
        {
            if (kind == (int)OBJDB_SOLAR)
            {
                largeObjects.Clear();
            }
            lists[kind].remove_all(keep, true);
        }
        ObjDB_FreeSpatial();
    }

    public static void ObjDB_Update(float dt)
    {
        foreach (int kind in KIND_ORDER)
        {
            if (kind != (int)OBJDB_SOLAR)
            {
                lists[kind].update(dt);
                continue;
            }

            if (spatial == null)
            {
                continue;
            }

            ISpatialPartition.Result_2048 result = new();
            spatial.query(new Geometry.Sphere(GetCurrentCamera()!.Position, SOLAR_UPDATE_RANGE), result);
            for (uint i = 0; i < result.count; i++)
            {
                IObjRW? @object = (IObjRW?)result[i];
                ObjectType type = OBJ_NONE;
                bool selected = !(@object.cobject().get_radius() > LARGE_RADIUS);
                if (!selected)
                {
                    @object.get_type(ref type);
                    selected = (type & OBJ_TRADELANE_RING) != 0;
                }
                if (selected)
                {
                    if (@object is GameObject game)
                    {
                        game.update(dt);
                    }
                }
            }

            foreach (GameObject? large in largeObjects)
            {
                large.update(dt);
            }
        }
    }

    public static void ObjDB_RemoveGone()
    {
        foreach (int kind in KIND_ORDER)
        {
            lists[kind].remove_gone();
        }
    }

    public static void ObjDB_UpdateRemote(float dt)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }

        foreach (RemoteObject? remote in remoteObjects)
        {
            CShip? ship = remote.ship;
            remote.time += dt;
            remote.simulation.Doit(dt);
            ref readonly Vector position = ref ship.get_position();
            Quaternion orientation = new Quaternion(ship.get_orientation());

            if (remote.simulation.CheckForSync(GetCurrentCamera()!.Position, position, orientation))
            {
                SSPObjUpdateInfo info = new();
                info.objID = ship.id;
                info.dir = orientation;
                info.pos = ship.get_position();
                info.timestamp = remote.time;
                info.throttle = ship.get_throttle();
                info.state = (sbyte)ship.behaviorID.ToInt();
                Globals.g_pServer.SPObjUpdate(info, clientID);
                remote.simulation.RemoteUpdate(ship.get_position(), orientation, info.timestamp);
            }
        }
    }

    public static GameObject? ObjDB_FindByID(uint id, int kind)
    {
        if (IsNullID(id))
        {
            return null;
        }
        if (kind != (int)OBJDB_ANY)
        {
            return FindOfKind(id, kind);
        }

        global::System.ReadOnlySpan<int> kinds = [(int)OBJDB_SHIP, (int)OBJDB_GUIDED, (int)OBJDB_MINE, (int)OBJDB_COUNTERMEASURE, (int)OBJDB_LOOT, (int)OBJDB_SOLAR];
        foreach (int each in kinds)
        {
            if (FindOfKind(id, each) is GameObject found)
            {
                return found;
            }
        }
        return null;
    }

    public static GameObject? ObjDB_FindByReputation(uint id, int kind)
    {
        if (IsNullID(id))
        {
            return null;
        }
        if (kind != (int)OBJDB_ANY)
        {
            return FindOfKind(id, kind);
        }

        GameObject? found = FindOfVibe(id, (int)OBJDB_SHIP);
        return found != null ? found : FindOfVibe(id, (int)OBJDB_SOLAR);
    }

    public static GameObject? ObjDB_Find(CObject? @object)
    {
        switch (@object.objectClass)
        {
            case CObject.Class.CGUIDED_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_GUIDED);
            case CObject.Class.CBEAM_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_BEAM);
            case CObject.Class.CMINE_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_MINE);
            case CObject.Class.CCOUNTERMEASURE_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_COUNTERMEASURE);
            case CObject.Class.COBJECT_MASK:
                return FindCObjectOfKind(@object, (int)OBJDB_OBJECT);
            case CObject.Class.CSOLAR_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_SOLAR);
            case CObject.Class.CLOOT_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_LOOT);
            case CObject.Class.CSHIP_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_SHIP);
            case CObject.Class.CASTEROID_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_ASTEROID);
            case CObject.Class.CDYNAMICASTEROID_OBJECT:
                return FindCObjectOfKind(@object, (int)OBJDB_DYNAMIC_ASTEROID);
            default:
                return null;
        }
    }
}

internal static partial class ObjDB_cpp
{
    internal const float LARGE_RADIUS = 200.0f;
    internal const float SOLAR_UPDATE_RANGE = 10000.0f;
    internal const ObjectType SPATIAL_TYPES = OBJ_SOLARS;
    internal static ObjectList[] lists = Arrays.New<ObjectList>((int)OBJDB_OBJECT + 1);
    internal static readonly int[] KIND_ORDER = new int[]
    {
        (int)OBJDB_SHIP, (int)OBJDB_BEAM, (int)OBJDB_GUIDED, (int)OBJDB_MINE, (int)OBJDB_COUNTERMEASURE, (int)OBJDB_SOLAR, (int)OBJDB_OBJECT, (int)OBJDB_LOOT,
        (int)OBJDB_ASTEROID, (int)OBJDB_DYNAMIC_ASTEROID
    };

    public partial class TraverseList
    {
        public ObjectType types;
        public int kind;
    }

    internal static readonly TraverseList[] TRAVERSE_ORDER = new TraverseList[]
    {
        new() { types = OBJ_SHIPS, kind = (int)OBJDB_SHIP },
        new() { types = OBJ_SOLARS, kind = (int)OBJDB_SOLAR },
        new() { types = OBJ_LOOT, kind = (int)OBJDB_LOOT },
        new() { types = OBJ_ASTEROID, kind = (int)OBJDB_ASTEROID },
        new() { types = OBJ_DYNAMIC_ASTEROID, kind = (int)OBJDB_DYNAMIC_ASTEROID },
        new() { types = OBJ_GUIDED, kind = (int)OBJDB_GUIDED },
        new() { types = OBJ_MINE, kind = (int)OBJDB_MINE },
        new() { types = OBJ_COUNTERMEASURE, kind = (int)OBJDB_COUNTERMEASURE },
        new() { types = OBJ_BULLET, kind = (int)OBJDB_BEAM },
    };

    internal static ObjectList? GetList(int kind)
    {
        return kind >= (int)OBJDB_SHIP && kind <= (int)OBJDB_OBJECT ? lists[kind] : null;
    }

    internal static List<GameObject> largeObjects = [];
    internal static ISpatialPartition? spatial;

    public partial class RemoteObject
    {
        public double time;
        public CShip? ship;
        public CRemotePhysicsSimulation simulation = new CRemotePhysicsSimulation_State();

        protected virtual void Destruct()
        {
            simulation.CRemotePhysicsSimulation_state.Delete();
        }

        public void Delete() => Destruct();
    }

    internal static List<RemoteObject> remoteObjects = [];

    internal static GameObject? FindOfKind(uint id, int kind)
    {
        for (GameObject? @object = ObjDB_First(kind); @object != null; @object = @object.next)
        {
            if (@object.get_id() == id)
            {
                return @object;
            }
        }
        return null;
    }

    internal static GameObject? FindOfVibe(uint vibe, int kind)
    {
        for (GameObject? @object = ObjDB_First(kind); @object != null; @object = @object.next)
        {
            if ((uint)CEqObj.cast(@object.CBase_state.cobj)!.vibe == vibe)
            {
                return @object;
            }
        }
        return null;
    }

    internal static GameObject? FindCObjectOfKind(CObject? cobject, int kind)
    {
        for (GameObject? @object = ObjDB_First(kind); @object != null; @object = @object.next)
        {
            if (@object.CBase_state.cobj == cobject)
            {
                return @object;
            }
        }
        return null;
    }

    internal static Object.IObjDBImpl objDB = new();
}
