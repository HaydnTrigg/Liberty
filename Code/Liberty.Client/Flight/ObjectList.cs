using System.Collections.Generic;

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
                Tail?.Next = null;
            }
            else
            {
                @object.Previous.Next = @object.Next;
                @object.Next.Previous = @object.Previous;
            }
            @object.Previous = null;
            @object.Next = null;
            @object.List = null;
            if (_byId.TryGetValue(@object.ListedId, out ClientGameObject? listed) && listed == @object)
            {
                _byId.Remove(@object.ListedId);
            }
            Count--;
        }
    }

    public int Count;
    public ClientGameObject? Head;
    public ClientGameObject? Tail;
    private readonly Dictionary<ObjectId, ClientGameObject> _byId = [];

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
        @object.List = this;
        @object.ListedId = @object.GetId();
        if (@object.ListedId != ObjectId.None)
        {
            _byId.TryAdd(@object.ListedId, @object);
        }
        Count++;
    }

    public ClientGameObject? Find(ObjectId id) => _byId.GetValueOrDefault(id);

    public void Remove(ClientGameObject? @object) => Unlink(@object);

    public void RemoveAll(List<ClientGameObject>? keep, bool destroy)
    {
        ClientGameObject? @object = Head;
        while (@object != null)
        {
            ClientGameObject? following = @object.Next;
            if (keep == null || !keep.Contains(@object))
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
}
