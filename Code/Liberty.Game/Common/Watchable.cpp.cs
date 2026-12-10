
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Watchable_cpp;

public partial interface Watchable
{
    uint unwatch() => unwatch(this);

    static uint unwatch(Watchable self)
    {
        uint count = 0;
        BaseWatcher? watcher = self.watchers;
        while (watcher != null)
        {
            BaseWatcher? following = watcher.next;
            count++;
            watcher.watched = null;
            watcher.next = null;
            watcher = following;
        }
        self.watchers = null;
        return count;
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

internal static partial class Watchable_cpp
{
}
