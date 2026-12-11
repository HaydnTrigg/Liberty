using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class RDLNodePtr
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
}

public partial class RenderDisplayList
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

    public List<RDLNodePtr> nodes = [];

    public void CopyFrom(RenderDisplayList other)
    {
        CopyNodes(other.nodes);
    }

    public void CopyNodes(List<RDLNodePtr> others)
    {
        if (others != nodes)
        {
            nodes.Clear();
            foreach (RDLNodePtr entry in others)
            {
                nodes.Add(entry.Clone());
            }
        }
    }
}
