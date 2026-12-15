using System;

namespace Liberty.Game.Common;

public class BaseWatcher
{
    public BaseWatcher()
    {
        Watched = null;
        Next = null;
    }

    protected virtual void Destruct()
    {
        Set(null);
    }

    public void Delete() => Destruct();

    public void Set(IWatchable? watchable)
    {
        if (watchable != Watched)
        {
            SetPointer(watchable);
        }
    }

    public void Clear()
    {
        Set(null);
    }

    public IWatchable? Watched;
    public BaseWatcher? Next;

    protected void SetPointer(IWatchable? watchable)
    {
        if (Watched != null)
        {
            if (Watched.Watchers == this)
            {
                Watched.Watchers = Next;
                Next = null;
            }
            else
            {
                BaseWatcher? link = Watched.Watchers;
                while (link != null && link.Next != this)
                {
                    link = link.Next;
                }
                if (link == null)
                {
                    throw new InvalidOperationException("The watcher is not in the list of the object it watches.");
                }
                link.Next = Next;
                Next = null;
            }
        }
        if (watchable != null)
        {
            Next = watchable.Watchers;
            watchable.Watchers = this;
        }
        Watched = watchable;
    }
}
