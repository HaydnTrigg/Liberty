
namespace Liberty.Game.Common;

public abstract partial class IObjDB
{
    public partial class Iterator
    {
        public object? node;
        public object? list;
        public ObjectType types;
    }

    public abstract IObjRW? traverse(IObjDB.Iterator it);

    public abstract IObjRW? find_object(uint id);

    public abstract Universe.ISystem? get_system();

    public virtual ISpatialPartition? get_spatial(ObjectType types)
    {
        return null;
    }
}
