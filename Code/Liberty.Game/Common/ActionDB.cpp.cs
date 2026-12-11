using System;

namespace Liberty.Game.Common;

public partial class IAction
{
    public virtual string? get_id()
    {
        return "";
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

}

public partial class ActionDB
{
    protected virtual void Destruct()
    {
        free();
    }

    public void Delete() => Destruct();

    public void add(IAction? action)
    {
        if (tail != null)
        {
            tail.next = action;
        }
        else
        {
            head = action;
        }
        tail = action;
    }

    public void update(float delta)
    {
        IAction? action = head;
        while (action != null)
        {
            IAction? following = action.next;
            if (!action.update(delta))
            {
                remove(action);
            }
            action = following;
        }
    }

    public void remove(IAction? action)
    {
        IAction? previous = null;
        IAction? current;
        for (current = head; current != null; current = current.next)
        {
            if (current == action)
            {
                if (previous != null)
                {
                    previous.next = current.next;
                }
                else
                {
                    head = current.next;
                }
                if (current == tail)
                {
                    tail = previous;
                }
                action!.next = null;
                break;
            }
            previous = current;
        }

        action?.Delete();
    }

    public IAction? find(string? id)
    {
        for (IAction? action = head; action != null; action = action.next)
        {
            if (string.Equals(id, action.get_id(), StringComparison.Ordinal))
            {
                return action;
            }
        }
        return null;
    }

    public int get_action_count()
    {
        int count = 0;
        for (IAction? action = head; action != null; action = action.next)
        {
            count++;
        }
        return count;
    }

    public void free()
    {
        IAction? action = head;
        while (action != null)
        {
            IAction? following = action.next;
            action.Delete();
            action = following;
        }
        head = null;
        tail = null;
    }
}

