using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class MetaList<T>
{
    public MetaList(bool keepSpareNodes = false)
    {
        Head = null;
        Tail = null;
        SpareNodes = null;
        KeepsSpareNodes = keepSpareNodes;
    }

    protected virtual void Destruct()
    {
        Free();
        FreeSpareNodes();
    }

    public void Delete() => Destruct();

    public void Prepend(T? item)
    {
        MetaNode<T> node = AllocateNode();
        node.Next = Head;
        node.Previous = null;
        node.Data = item;
        if (Head != null)
        {
            Head.Previous = node;
        }
        else
        {
            Tail = node;
        }
        Head = node;
    }

    public void Append(T? item)
    {
        MetaNode<T> node = AllocateNode();
        node.Previous = Tail;
        node.Next = null;
        node.Data = item;
        if (Tail != null)
        {
            Tail.Next = node;
        }
        else
        {
            Head = node;
        }
        Tail = node;
    }

    public void InsertAfter(MetaNode<T>? node, T? item)
    {
        if (node == null)
        {
            Prepend(item);
        }
        else if (node == Tail)
        {
            Append(item);
        }
        else
        {
            MetaNode<T> created = AllocateNode();
            created.Data = item;
            created.Previous = node;
            created.Next = node.Next;
            node.Next = created;
            created.RequiredNext.Previous = created;
        }
    }

    public void Remove(ref MetaNode<T>? node)
    {
        if (node == null)
        {
            return;
        }
        if (node == Head)
        {
            Head = node.Next;
            if (Head != null)
            {
                Head.Previous = null;
            }
            else
            {
                Tail = null;
            }
        }
        else if (node == Tail)
        {
            Tail = node.Previous;
            if (Tail != null)
            {
                Tail.Next = null;
            }
            else
            {
                Head = null;
            }
        }
        else
        {
            node.RequiredPrevious.Next = node.Next;
            node.RequiredNext.Previous = node.Previous;
        }
        MetaNode<T>? previous = node.Previous;
        FreeNode(node);
        node = previous;
    }

    public bool Traverse([NotNullWhen(true)] ref MetaNode<T>? node, bool forward = true)
    {
        if (node == null)
        {
            node = forward ? Head : Tail;
        }
        else if (forward)
        {
            node = node.Next;
        }
        else
        {
            node = node.Previous;
        }
        return node != null;
    }

    public MetaNode<T>? GetHead()
    {
        return Head;
    }

    public uint Count()
    {
        uint count = 0;
        for (MetaNode<T>? node = Head; node != null; node = node.Next)
        {
            count++;
        }
        return count;
    }

    public void Free()
    {
        MetaNode<T>? node = Head;
        while (node != null)
        {
            MetaNode<T> old = node;
            node = node.Next;
            FreeNode(old);
        }
        Head = null;
        Tail = null;
    }

    public void FreeSpareNodes()
    {
        MetaNode<T>? node = SpareNodes;
        while (node != null)
        {
            node = node.Next;
        }
        SpareNodes = null;
    }

    protected MetaNode<T> AllocateNode()
    {
        if (KeepsSpareNodes && SpareNodes != null)
        {
            MetaNode<T> node = SpareNodes;
            SpareNodes = SpareNodes.Next;
            return node;
        }
        return new MetaNode<T>();
    }

    protected void FreeNode(MetaNode<T>? node)
    {
        if (node == null)
        {
            return;
        }
        if (KeepsSpareNodes)
        {
            node.Next = SpareNodes;
            SpareNodes = node;
        }
    }

    protected MetaNode<T>? Head;
    protected MetaNode<T>? Tail;
    protected bool KeepsSpareNodes;
    protected MetaNode<T>? SpareNodes;
}
