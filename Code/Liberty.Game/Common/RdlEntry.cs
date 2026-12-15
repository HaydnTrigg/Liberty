using System;

namespace Liberty.Game.Common;

public class RdlEntry
{
    public RdlEntry(RdlNode other)
    {
        Node = other.Clone();
    }

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        if (Node != null)
        {
            Node.Delete();
            Node = null;
        }
    }

    public RdlNode? Node;

    public RdlNode RequiredNode => Node ?? throw new InvalidOperationException("The display list entry is empty.");

    public RdlEntry Clone()
    {
        return new RdlEntry(RequiredNode);
    }
}
