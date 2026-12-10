
namespace Liberty.Game.Server;

public partial class ObjectList : MetaList<GameObject>
{
    public ObjectList() : base(true)
    {
    }

    public new ObjectList Clone()
    {
        ObjectList copy = new ObjectList();
        copy.use_heap = false;
        return copy;
    }

    public void CopyFrom(ObjectList other)
    {
        base.CopyFrom(other);
    }
}
