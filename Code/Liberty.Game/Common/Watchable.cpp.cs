
namespace Liberty.Game.Common;

public partial interface Watchable
{
    static void unwatch(Watchable self)
    {
        BaseWatcher? watcher = self.watchers;
        while (watcher != null)
        {
            BaseWatcher? following = watcher.next;
            watcher.watched = null;
            watcher.next = null;
            watcher = following;
        }
        self.watchers = null;
    }
}

public partial class BaseWatcher
{
    protected void set_pointer(Watchable? watchable)
    {
        if (watched != null)
        {
            if (watched.watchers == this)
            {
                watched.watchers = next;
                next = null;
            }
            else
            {
                for (BaseWatcher link = watched.watchers!; ; link = link.next!)
                {
                    if (link.next == this)
                    {
                        link.next = next;
                        next = null;
                        break;
                    }
                }
            }
        }
        if (watchable != null)
        {
            next = watchable.watchers;
            watchable.watchers = this;
        }
        watched = watchable;
    }
}

