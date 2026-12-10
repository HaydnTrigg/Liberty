
namespace Liberty.Game.Common;

public partial class MetaNode<T>
{
    public MetaNode<T>? next;
    public MetaNode<T>? prev;
    public T? data;
}

public partial class MetaList<T>
{
    public MetaList(bool use_node_heap = false)
    {
        head = null;
        tail = null;
        heap = null;
        use_heap = use_node_heap;
    }

    protected virtual void Destruct()
    {
        free();
        free_heap();
    }

    public void Delete() => Destruct();

    public void prepend(T? item)
    {
        MetaNode<T> node = alloc_node();
        node.next = head;
        node.prev = null;
        node.data = item;
        if (head != null)
        {
            head.prev = node;
        }
        else
        {
            tail = node;
        }
        head = node;
    }

    public void append(T? item)
    {
        MetaNode<T> node = alloc_node();
        node.prev = tail;
        node.next = null;
        node.data = item;
        if (tail != null)
        {
            tail.next = node;
        }
        else
        {
            head = node;
        }
        tail = node;
    }

    public void append(MetaList<T> list)
    {
        if (list.head != null)
        {
            if (tail != null)
            {
                tail.next = list.head;
                list.head.prev = tail;
            }
            else
            {
                head = list.head;
            }
            tail = list.tail;
            list.tail = null;
            list.head = null;
        }
    }

    public void insert_after(MetaNode<T>? node, T? item)
    {
        if (node == null)
        {
            prepend(item);
        }
        else if (node == tail)
        {
            append(item);
        }
        else
        {
            MetaNode<T> created = alloc_node();
            created.data = item;
            created.prev = node;
            created.next = node.next;
            node.next = created;
            created.next!.prev = created;
        }
    }

    public void remove(ref MetaNode<T>? node)
    {
        if (node == null)
        {
            return;
        }
        if (node == head)
        {
            head = node.next;
            if (head != null)
            {
                head.prev = null;
            }
            else
            {
                tail = null;
            }
        }
        else if (node == tail)
        {
            tail = node.prev;
            if (tail != null)
            {
                tail.next = null;
            }
            else
            {
                head = null;
            }
        }
        else
        {
            node.prev!.next = node.next;
            node.next!.prev = node.prev;
        }
        MetaNode<T>? prev = node.prev;
        free_node(node);
        node = prev;
    }

    public bool traverse(ref MetaNode<T>? node, bool forward = true)
    {
        if (node == null)
        {
            node = forward ? head : tail;
        }
        else if (forward)
        {
            node = node.next;
        }
        else
        {
            node = node.prev;
        }
        return node != null;
    }

    public MetaNode<T>? get_head()
    {
        return head;
    }

    public MetaNode<T>? get_tail()
    {
        return tail;
    }

    public uint count()
    {
        uint n = 0;
        for (MetaNode<T>? node = head; node != null; node = node.next)
        {
            n++;
        }
        return n;
    }

    public void free()
    {
        MetaNode<T>? node = head;
        while (node != null)
        {
            MetaNode<T> old = node;
            node = node.next;
            free_node(old);
        }
        head = null;
        tail = null;
    }

    public void free_heap()
    {
        MetaNode<T>? node = heap;
        while (node != null)
        {
            node = node.next;
        }
        heap = null;
    }

    protected MetaNode<T>? alloc_node()
    {
        if (use_heap && heap != null)
        {
            MetaNode<T> node = heap;
            heap = heap.next;
            return node;
        }
        return new MetaNode<T>();
    }

    protected void free_node(MetaNode<T>? node)
    {
        if (node == null)
        {
            return;
        }
        if (use_heap)
        {
            node.next = heap;
            heap = node;
        }
        else
        {
        }
    }

    protected MetaNode<T>? head;
    protected MetaNode<T>? tail;
    protected bool use_heap;
    protected MetaNode<T>? heap;

    public MetaList<T> Clone()
    {
        return new MetaList<T>(false);
    }

    public void CopyFrom(MetaList<T> other)
    {
    }
}

public partial class OwnerList<T> : MetaList<T>
{
    public OwnerList()
    {
    }

    protected override void Destruct()
    {
        free();
        base.Destruct();
    }

    public new void free()
    {
        MetaNode<T>? node = null;
        while (this.traverse(ref node, true))
        {
            node!.data = default;
        }
        base.free();
    }

    public new OwnerList<T> Clone()
    {
        return new OwnerList<T>();
    }

    public void CopyFrom(OwnerList<T> other)
    {
    }
}
