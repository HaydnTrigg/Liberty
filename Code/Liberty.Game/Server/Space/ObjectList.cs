namespace Liberty.Game.Server.Space;

public class ObjectList : MetaList<ServerObject>
{
    public ObjectList() : base(true)
    {
    }

    public new ObjectList Clone()
    {
        ObjectList copy = new ObjectList();
        copy.KeepsSpareNodes = false;
        return copy;
    }

    public MetaNode<ServerObject>? Find(uint id)
    {
        MetaNode<ServerObject>? node = null;
        while (Traverse(ref node))
        {
            if (node.Data.GetId() == id)
            {
                break;
            }
        }
        return node;
    }

    public void Update(float delta, ObjectList dead)
    {
        MetaNode<ServerObject>? node = null;
        while (Traverse(ref node))
        {
            if (!node.Data.Update(delta))
            {
                ServerObject? @object = node.Data;
                Remove(ref node);
                dead.Add(@object);
            }
        }
    }

    public uint Find(global::System.Span<uint> ids, uint maxIds, in Vector position, float radius, ObjectType types)
    {
        float radiusSquared = radius * radius;
        uint count = 0;
        MetaNode<ServerObject>? node = null;
        while (count < maxIds && Traverse(ref node))
        {
            ServerObject? @object = node.Data;
            SimpleObject? simple = ObjectCast.To<SimpleObject>(@object);
            if (simple == null || (simple.GetObjectType() & types) == 0)
            {
                continue;
            }

            if ((types & ObjectType.Ships) != 0 && @object.IsDead())
            {
                continue;
            }

            if (radius < 0.0 || (position - simple.GetPosition()).MagnitudeSquared() <= radiusSquared)
            {
                ids[(int)count++] = simple.GetId();
            }
        }
        return count;
    }

    public uint CountOfType(ObjectType types)
    {
        uint matching = 0;
        MetaNode<ServerObject>? node = null;
        while (Traverse(ref node))
        {
            if ((node.Data.GetObjectType() & types) != 0)
            {
                matching++;
            }
        }
        return matching;
    }

    public void Add(ServerObject? @object)
    {
        global::System.Diagnostics.Debug.Assert(@object.Link.CommonObject != null, "adding a null cobject to ObjectList");

        uint id = @object.GetId();
        if (id != 0)
        {
            if ((id & SystemDatabase.SolarIdBit) != 0)
            {
                ServerModule.Current._globalSolarMap[id] = @object;
            }
            else
            {
                ServerModule.Current._globalNonSolarMap[id] = @object;
            }
        }
        Append(@object);
    }
}
