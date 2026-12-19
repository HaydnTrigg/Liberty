using System;

namespace Liberty.Game.Common;

public abstract class SpaceObjectDatabase
{
    public class Iterator
    {
        public object? Node;
        public object? List;
        public int Index;
        public ObjectTypeSet Types;
    }

    public abstract SpaceObject? Traverse(SpaceObjectDatabase.Iterator iterator);

    public abstract SpaceObject? FindObject(ObjectId id);

    public SpaceObject RequireObject(ObjectId id)
    {
        return FindObject(id) ?? throw new InvalidOperationException("The object database has no such object.");
    }

    public abstract Universe.StarSystem? GetSystem();

    public Universe.StarSystem RequiredSystem => GetSystem() ?? throw new InvalidOperationException("The object database has no star system.");

    public virtual SpatialPartition<SpaceObject>? GetSpatial(ObjectTypeSet types)
    {
        return null;
    }

    public SpatialPartition<SpaceObject> RequireSpatial(ObjectTypeSet types)
    {
        return GetSpatial(types) ?? throw new InvalidOperationException("The objects of the types have no spatial index.");
    }
}
