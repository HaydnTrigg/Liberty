namespace Liberty.Game.Common;

public class ScanList
{
    public interface IFilter
    {
        bool Accepts(SpaceObject candidate);
    }

    private const int MaxObjectCount = 256;

    public Watcher<SpaceObject>[] Objects = Arrays.New(MaxObjectCount, () => new Watcher<SpaceObject>());

    public int Count;

    public int Capacity;

    private readonly SpatialPartition<SpaceObject>.QueryResult _found = new();

    private readonly SpaceObjectDatabase.Iterator _iterator = new();

    protected virtual void Destruct()
    {
        for (int watcherIndex = Objects.Length - 1; watcherIndex >= 0; watcherIndex--)
        {
            Objects[watcherIndex].Delete();
        }
    }

    public void Delete() => Destruct();

    public ScanList()
    {
        Reset();
    }

    public void Reset()
    {
        Count = 0;
        Capacity = MaxObjectCount;
    }

    public void AddInRange(in Vector position, float range, SpaceObjectDatabase database, ObjectTypeSet types, ScanList.IFilter filter)
    {
        float rangeSquared = range * range;

        SpatialPartition<SpaceObject>? spatial;
        if (types.Overlaps(ObjectTypeSet.Solars) && (spatial = database.GetSpatial(ObjectTypeSet.Solars)) != null)
        {
            SpatialPartition<SpaceObject>.QueryResult found = _found;
            found.Clear();
            if (spatial.Query(new Geometry.Sphere(position, range), found) > 0)
            {
                for (uint foundIndex = 0; foundIndex < found.Count && Count < Capacity; foundIndex++)
                {
                    SpaceObject solar = found.Require(foundIndex);
                    if (filter.Accepts(solar))
                    {
                        Objects[Count++].CopyFrom(solar);
                    }
                }
            }
        }

        SpaceObjectDatabase.Iterator iterator = _iterator;
        iterator.List = null;
        iterator.Node = null;
        iterator.Index = 0;
        iterator.Types = types.Except(ObjectTypeSet.Solars);
        for (SpaceObject? candidate = database.Traverse(iterator); candidate != null; candidate = database.Traverse(iterator))
        {
            Vector delta = candidate.GetPosition() - position;
            if (delta.X * delta.X + delta.Y * delta.Y + delta.Z * delta.Z < rangeSquared)
            {
                if (Count >= Capacity)
                {
                    break;
                }
                if (filter.Accepts(candidate))
                {
                    Objects[Count++].CopyFrom(candidate);
                }
            }
        }
    }
}
