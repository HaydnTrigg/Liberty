namespace Liberty.Game.Common;

public class BaseWatcher
{
    protected virtual void Destruct()
    {
        Set(null);
    }

    public void Delete() => Destruct();

    public IWatchable? Watched { get; private set; }

    internal int WatchIndex;

    public void Set(IWatchable? watchable)
    {
        if (watchable == Watched)
        {
            return;
        }
        if (Watched != null)
        {
            Watched.WatchableState.Remove(this);
        }
        Watched = watchable;
        if (watchable != null)
        {
            watchable.WatchableState.Add(this);
        }
    }

    public void Clear()
    {
        Set(null);
    }

    internal void Gone()
    {
        Watched = null;
    }
}
