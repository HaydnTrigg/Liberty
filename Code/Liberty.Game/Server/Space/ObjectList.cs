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

    public MetaNode<ServerObject>? Find(ObjectId id)
    {
        MetaNode<ServerObject>? node = null;
        while (Traverse(ref node))
        {
            if (node.RequiredData.GetId() == id)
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
            if (!node.RequiredData.Update(delta))
            {
                ServerObject @object = node.RequiredData;
                Remove(ref node);
                dead.Add(@object);
            }
        }
    }

    public uint Find(global::System.Span<ObjectId> ids, uint maxIds, in Vector position, float radius, ObjectTypeSet types)
    {
        float radiusSquared = radius * radius;
        uint count = 0;
        MetaNode<ServerObject>? node = null;
        while (count < maxIds && Traverse(ref node))
        {
            ServerObject @object = node.RequiredData;
            SimpleObject? simple = @object.GetCommonObject() as SimpleObject;
            if (simple == null || !types.Contains(simple.GetObjectType()))
            {
                continue;
            }

            if (types.Overlaps(ObjectTypeSet.Ships) && @object.IsDead())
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

    public uint CountOfType(ObjectTypeSet types)
    {
        uint matching = 0;
        MetaNode<ServerObject>? node = null;
        while (Traverse(ref node))
        {
            if (types.Contains(node.RequiredData.GetObjectType()))
            {
                matching++;
            }
        }
        return matching;
    }

    public void Add(ServerObject @object)
    {
        global::System.Diagnostics.Debug.Assert(@object.Link.CommonObject != null, "adding a null cobject to ObjectList");

        ObjectId id = @object.GetId();
        if (id != ObjectId.None)
        {
            if (id.IsStatic)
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
