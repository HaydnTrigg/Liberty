
namespace Liberty.Game.Common;

public partial class ScanList
{
    public ScanList()
    {
        reset();
    }

    public void reset()
    {
        count = 0;
        room = 256;
    }

    public void add_in_range(in Vector position, float range, IObjDB? objects, ObjectType types, ScanList.Filter? filter)
    {
        float range_squared = range * range;

        ISpatialPartition? spatial;
        if ((types & OBJ_SOLARS) != 0 && (spatial = objects!.get_spatial(OBJ_SOLARS)) != null)
        {
            ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
            if (spatial.query(new Geometry.Sphere(position, range), found) > 0)
            {
                for (uint i = 0; i < found.count && count < room; i++)
                {
                    IObjRW? obj = (IObjRW?)found[i];
                    if (filter!.add_obj(obj))
                    {
                        list[count++].CopyFrom(obj);
                    }
                }
            }
        }

        IObjDB.Iterator it = new IObjDB.Iterator();
        it.list = null;
        it.node = null;
        it.types = types & ~OBJ_SOLARS;
        for (IObjRW? obj = objects!.traverse(it); obj != null; obj = objects.traverse(it))
        {
            Vector delta = obj.get_position() - position;
            if (delta.X * delta.X + delta.Y * delta.Y + delta.Z * delta.Z < range_squared)
            {
                if (count >= room)
                {
                    break;
                }
                if (filter!.add_obj(obj))
                {
                    list[count++].CopyFrom(obj);
                }
            }
        }
    }
}

