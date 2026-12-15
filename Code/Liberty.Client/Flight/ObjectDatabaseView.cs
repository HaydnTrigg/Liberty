using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class ObjectDatabaseView : SpaceObjectDatabase
{
    public override SpaceObject? FindObject(ObjectId id)
    {
        return ObjectDatabase.FindById(id, ObjectKind.Any);
    }

    public override Universe.StarSystem? GetSystem()
    {
        return CurrentSystem.GetSystem();
    }

    public override SpatialPartition<SpaceObject>? GetSpatial(ObjectTypeSet types)
    {
        return types.Overlaps(ObjectTypeSet.Solars) ? ObjectDatabase.s_spatialIndex : null;
    }

    public static SpaceObject? NextIn(ObjectTypeSet types, ObjectList objects, ref object? node, ref object? list)
    {
        if (list != null && list != (object)objects)
        {
            return null;
        }

        ClientGameObject? cursor = (ClientGameObject?)node;
        ClientGameObject? @object;
        while ((@object = objects.Next(ref cursor)) != null)
        {
            if (types.Contains(@object.RequireCommonObject<SimpleObject>().Type))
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

    public override SpaceObject? Traverse(SpaceObjectDatabase.Iterator iterator)
    {
        SpaceObject? @object = null;
        foreach (ObjectDatabase.TraversedKind entry in ObjectDatabase.s_traverseOrder)
        {
            if (iterator.Types.Overlaps(entry.Types) && @object == null)
            {
                @object = NextIn(iterator.Types, ObjectDatabase.s_lists[(int)entry.Kind], ref iterator.Node, ref iterator.List);
            }
        }
        return @object;
    }
}
