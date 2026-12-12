namespace Liberty.Client.Interface;

public class LinkTree<T> where T : LinkTree<T>
{
    public LinkTree()
    {
        Parent = null;
        Next = null;
        Child = null;
    }

    public void Link(T? item)
    {
        T? last = null;
        T? node = Child;
        while (node != null)
        {
            last = node;
            node = node.Next;
        }
        if (last != null)
        {
            last.Next = item;
            item!.Next = node;
        }
        else
        {
            item!.Next = Child;
            Child = item;
        }
    }

    public void Unlink(T? item)
    {
        T? last = null;
        for (T? node = Child; node != null; node = node.Next)
        {
            if (node == item)
            {
                if (last != null)
                {
                    last.Next = node.Next;
                }
                else
                {
                    Child = node.Next;
                }
                return;
            }
            last = node;
        }
    }

    public T? Parent;

    public T? Next;

    public T? Child;
}
