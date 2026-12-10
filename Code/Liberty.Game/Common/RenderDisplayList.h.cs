
namespace Liberty.Game.Common;

public partial class RDLNodePtr : IClone<RDLNodePtr>
{
    public RDLNodePtr(RDLNode other)
    {
        node = other.Clone();
    }

    protected virtual void Destruct()
    {
        clear();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        if (node != null)
        {
            node.Delete();
            node = null;
        }
    }

    public RDLNode? node;

    public RDLNodePtr Clone()
    {
        return new RDLNodePtr(node!);
    }

    public void CopyFrom(RDLNodePtr other)
    {
        if (!ReferenceEquals(this, other))
        {
            RDLNode? copy = other.node!.Clone();
            clear();
            node = copy;
        }
    }
}

public partial class RenderDisplayList : IClone<RenderDisplayList>
{
    public RenderDisplayList()
    {
    }

    protected virtual void Destruct()
    {
        foreach (RDLNodePtr entry in nodes)
        {
            entry.Delete();
        }
    }

    public void Delete() => Destruct();

    public StdList<RDLNodePtr> nodes = new();

    public RenderDisplayList Clone()
    {
        RenderDisplayList copy = new();
        copy.nodes = nodes.CloneDeep();
        return copy;
    }

    public void CopyFrom(RenderDisplayList other)
    {
        nodes.CopyFromDeep(other.nodes);
    }
}
