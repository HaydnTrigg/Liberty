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
                for (BaseWatcher link = Watched.Watchers!; ; link = link.Next!)
                {
                    if (link.Next == this)
                    {
                        link.Next = Next;
                        Next = null;
                        break;
                    }
                }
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
