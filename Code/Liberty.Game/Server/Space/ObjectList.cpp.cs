
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ObjectList_cpp;

public partial class ObjectList
{
    public MetaNode<GameObject>? find(uint id)
    {
        MetaNode<GameObject>? node = null;
        while (traverse(ref node))
        {
            if (node.data.get_id() == id)
            {
                break;
            }
        }
        return node;
    }

    public void update(float delta, ObjectList dead)
    {
        MetaNode<GameObject>? node = null;
        while (traverse(ref node))
        {
            if (!node.data.update(delta))
            {
                GameObject? @object = node.data;
                remove(ref node);
                dead.add(@object);
            }
        }
    }

    public uint find(global::System.Span<uint> ids, uint max_ids, in Vector position, float radius, ObjectType types)
    {
        float radiusSq = radius * radius;
        uint count = 0;
        MetaNode<GameObject>? node = null;
        while (count < max_ids && traverse(ref node))
        {
            GameObject? @object = node.data;
            CSimple? simple = CObjectCast<CSimple>(@object);
            if (simple == null || (simple.get_type() & types) == 0)
            {
                continue;
            }

            if ((types & OBJ_SHIPS) != 0 && @object.is_dead())
            {
                continue;
            }

            if (radius < 0.0 || (position - simple.get_position()).MagnitudeSquared() <= radiusSq)
            {
                ids[(int)count++] = simple.get_id();
            }
        }
        return count;
    }

    public uint count(ObjectType types)
    {
        uint n = 0;
        MetaNode<GameObject>? node = null;
        while (traverse(ref node))
        {
            if ((node.data.get_object_type() & types) != 0)
            {
                n++;
            }
        }
        return n;
    }

    public void add(GameObject? @object)
    {
        global::System.Diagnostics.Debug.Assert(@object.CBase_state.cobj != null, "adding a null cobject to ObjectList");

        uint id = @object.get_id();
        if (id != 0)
        {
            if ((id & SysDB.solarHashConst) != 0)
            {
                ServerModule.Current.globalSolarMap[id] = @object;
            }
            else
            {
                ServerModule.Current.globalNonSolarMap[id] = @object;
            }
        }
        append(@object);
    }
}

internal static partial class ObjectList_cpp
{
}
