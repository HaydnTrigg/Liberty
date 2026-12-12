namespace Liberty.Game.Common;

public class OwnerList<T> : MetaList<T>
{
    public OwnerList()
    {
    }

    protected override void Destruct()
    {
        Free();
        base.Destruct();
    }

    public new void Free()
    {
        MetaNode<T>? node = null;
        while (this.Traverse(ref node, true))
        {
            node!.Data = default;
        }
        base.Free();
    }
}
