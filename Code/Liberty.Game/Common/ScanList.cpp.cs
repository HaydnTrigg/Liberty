
namespace Liberty.Game.Common;
using static Liberty.Game.Common.ScanList_cpp;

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

    public bool add(IObjRW? obj)
    {
        if (count < room)
        {
            list[count++].CopyFrom(obj);
            return true;
        }
        return false;
    }

    public void remove(IObjRW? obj)
    {
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            IObjRW? listed = list[i].get();
            if (listed != obj)
            {
                list[kept++].CopyFrom(listed);
            }
        }
        count = kept;
    }

    public int add_in_range(in Vector position, float range, IObjDB? objects, uint types, ScanList.Filter? filter)
    {
        float range_squared = range * range;
        int added = 0;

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
                        added++;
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
                    added++;
                }
            }
        }
        return added;
    }
}

internal static partial class ScanList_cpp
{
}
