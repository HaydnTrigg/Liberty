namespace Liberty.Game.Common;

public interface IWatchable
{
    WatchableState WatchableState { get; }

    ref BaseWatcher? Watchers => ref WatchableState.Watchers;

    static void Construct(IWatchable self)
    {
        self.Watchers = null;
    }

    static void Destruct(IWatchable self)
    {
        Unwatch(self);
    }

    static void Unwatch(IWatchable self)
    {
        BaseWatcher? watcher = self.Watchers;
        while (watcher != null)
        {
            BaseWatcher? following = watcher.Next;
            watcher.Watched = null;
            watcher.Next = null;
            watcher = following;
        }
        self.Watchers = null;
    }
}
