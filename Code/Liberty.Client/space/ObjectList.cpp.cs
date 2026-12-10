
namespace Liberty.Client;
using static Liberty.Client.ObjectList_cpp;

public partial class ObjectList
{
    public ObjectList()
    {
        count = 0;
        head = null;
        tail = null;
    }

    public GameObject? next(ref GameObject? @object)
    {
        @object = @object == null ? head : @object.next;
        return @object;
    }

    public void add(GameObject? @object)
    {
        if (@object == null)
        {
            return;
        }

        @object.prev = tail;
        if (tail != null)
        {
            tail.next = @object;
        }
        else
        {
            head = @object;
        }
        tail = @object;
        @object.next = null;
        count++;
    }

    public void remove(GameObject? @object)
    {
        unlink(@object);
    }

    public void remove_all(MetaList<GameObject>? keep, bool destroy)
    {
        GameObject? @object = head;
        while (@object != null)
        {
            GameObject? following = @object.next;
            if (keep == null || !IsKept(keep, @object))
            {
                unlink(@object);
                if (destroy)
                {
                    @object.Delete();
                }
            }
            @object = following;
        }
    }

    public void update(float dt)
    {
        for (GameObject? @object = head; @object != null; @object = @object.next)
        {
            @object.update(dt);
        }
    }

    public void remove_gone()
    {
        GameObject? @object = head;
        while (@object != null)
        {
            GameObject? following = @object.next;
            if (@object.is_vanished())
            {
                ObjDB_Remove(@object);
                @object.Delete();
            }
            @object = following;
        }
    }
}

internal static partial class ObjectList_cpp
{
    internal static bool IsKept(MetaList<GameObject>? keep, GameObject? @object)
    {
        MetaNode<GameObject>? node = null;
        while (keep!.traverse(ref node))
        {
            if (node!.data == @object)
            {
                return true;
            }
        }
        return false;
    }
}
