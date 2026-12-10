
namespace Liberty.Game.Common;

public partial class GoodDescList : OwnerList<GoodDesc>
{
    public GoodDescList()
    {
    }

    public new GoodDescList Clone()
    {
        GoodDescList copy = new();
        copy.use_heap = use_heap;

        MetaNode<GoodDesc>? node = null;
        while (traverse(ref node))
        {
            copy.append(node.data.Clone());
        }
        return copy;
    }

    public void CopyFrom(GoodDescList other)
    {
        MetaNode<GoodDesc>? node = null;
        while (other.traverse(ref node))
        {
            append(node.data.Clone());
        }
    }
}
