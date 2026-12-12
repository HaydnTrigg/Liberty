namespace Liberty.Game.Common;

public abstract class SpaceObjectDatabase
{
    public class Iterator
    {
        public object? Node;
        public object? List;
        public ObjectType Types;
    }

    public abstract SpaceObject? Traverse(SpaceObjectDatabase.Iterator iterator);

    public abstract SpaceObject? FindObject(uint id);

    public abstract Universe.StarSystem? GetSystem();

    public virtual SpatialPartition? GetSpatial(ObjectType types)
    {
        return null;
    }
}
