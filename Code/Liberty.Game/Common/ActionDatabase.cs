using System;

namespace Liberty.Game.Common;

public class ActionDatabase
{
    public ActionDatabase()
    {
        Head = null;
        Tail = null;
    }

    public ObjectAction? Head;
    public ObjectAction? Tail;

    protected virtual void Destruct()
    {
        Free();
    }

    public void Delete() => Destruct();

    public void Add(ObjectAction? action)
    {
        if (Tail != null)
        {
            Tail.Next = action;
        }
        else
        {
            Head = action;
        }
        Tail = action;
    }

    public void Update(float delta)
    {
        ObjectAction? action = Head;
        while (action != null)
        {
            ObjectAction? following = action.Next;
            if (!action.Update(delta))
            {
                Remove(action);
            }
            action = following;
        }
    }

    public void Remove(ObjectAction? action)
    {
        ObjectAction? previous = null;
        ObjectAction? current;
        for (current = Head; current != null; current = current.Next)
        {
            if (current == action)
            {
                if (previous != null)
                {
                    previous.Next = current.Next;
                }
                else
                {
                    Head = current.Next;
                }
                if (current == Tail)
                {
                    Tail = previous;
                }
                action!.Next = null;
                break;
            }
            previous = current;
        }

        action?.Delete();
    }

    public ObjectAction? Find(string? id)
    {
        for (ObjectAction? action = Head; action != null; action = action.Next)
        {
            if (string.Equals(id, action.GetId(), StringComparison.Ordinal))
            {
                return action;
            }
        }
        return null;
    }

    public int GetActionCount()
    {
        int count = 0;
        for (ObjectAction? action = Head; action != null; action = action.Next)
        {
            count++;
        }
        return count;
    }

    public void Free()
    {
        ObjectAction? action = Head;
        while (action != null)
        {
            ObjectAction? following = action.Next;
            action.Delete();
            action = following;
        }
        Head = null;
        Tail = null;
    }
}
