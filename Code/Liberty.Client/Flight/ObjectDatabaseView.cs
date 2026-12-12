namespace Liberty.Client.Flight;

public class ObjectDatabaseView : SpaceObjectDatabase
{
    public override SpaceObject? FindObject(uint id)
    {
        return ObjectDatabase.FindById(id, (int)ObjectKind.Any);
    }

    public override Universe.StarSystem? GetSystem()
    {
        return CurrentSystem.GetSystem();
    }

    public override SpatialPartition? GetSpatial(ObjectType types)
    {
        return (types & ObjectDatabase.SpatialTypes) != 0 ? ObjectDatabase.s_spatialIndex : null;
    }

    public static SpaceObject? NextIn(ObjectType types, ObjectList objects, ref object? node, ref object? list)
    {
        if (list != null && list != (object)objects)
        {
            return null;
        }

        ClientGameObject? cursor = (ClientGameObject?)node;
        ClientGameObject? @object;
        while ((@object = objects.Next(ref cursor)) != null)
        {
            if ((SimpleObject.Cast(@object.Link.CommonObject)!.Type & types) != 0)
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
            if ((iterator.Types & entry.Types) != 0 && @object == null)
            {
                @object = NextIn(iterator.Types, ObjectDatabase.s_lists[entry.Kind], ref iterator.Node, ref iterator.List);
            }
        }
        return @object;
    }
}
