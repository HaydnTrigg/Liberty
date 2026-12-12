namespace Liberty.Client.Flight;

public class ObjectList
{
    public void Unlink(ClientGameObject? @object)
    {
        if (@object != null)
        {
            if (@object.Previous == null)
            {
                Head = @object.Next;
                if (Head != null)
                {
                    Head.Previous = null;
                }
                else
                {
                    Tail = null;
                }
            }
            else if (@object.Next == null)
            {
                Tail = @object.Previous;
                if (Tail != null)
                {
                    Tail.Next = null;
                }
            }
            else
            {
                @object.Previous.Next = @object.Next;
                @object.Next.Previous = @object.Previous;
            }
            @object.Previous = null;
            @object.Next = null;
            Count--;
        }
    }

    public int Count;
    public ClientGameObject? Head;
    public ClientGameObject? Tail;

    public ObjectList()
    {
        Count = 0;
        Head = null;
        Tail = null;
    }

    public ClientGameObject? Next(ref ClientGameObject? @object)
    {
        @object = @object == null ? Head : @object.Next;
        return @object;
    }

    public void Add(ClientGameObject? @object)
    {
        if (@object == null)
        {
            return;
        }

        @object.Previous = Tail;
        if (Tail != null)
        {
            Tail.Next = @object;
        }
        else
        {
            Head = @object;
        }
        Tail = @object;
        @object.Next = null;
        Count++;
    }

    public void Remove(ClientGameObject? @object)
    {
        Unlink(@object);
    }

    public void RemoveAll(MetaList<ClientGameObject>? keep, bool destroy)
    {
        ClientGameObject? @object = Head;
        while (@object != null)
        {
            ClientGameObject? following = @object.Next;
            if (keep == null || !IsKept(keep, @object))
            {
                Unlink(@object);
                if (destroy)
                {
                    @object.Delete();
                }
            }
            @object = following;
        }
    }

    public void Update(float delta)
    {
        for (ClientGameObject? @object = Head; @object != null; @object = @object.Next)
        {
            @object.Update(delta);
        }
    }

    public void RemoveGone()
    {
        ClientGameObject? @object = Head;
        while (@object != null)
        {
            ClientGameObject? following = @object.Next;
            if (@object.IsVanished())
            {
                ObjectDatabase.Remove(@object);
                @object.Delete();
            }
            @object = following;
        }
    }

    internal static bool IsKept(MetaList<ClientGameObject>? keep, ClientGameObject? @object)
    {
        MetaNode<ClientGameObject>? node = null;
        while (keep!.Traverse(ref node))
        {
            if (node!.Data == @object)
            {
                return true;
            }
        }
        return false;
    }
}
