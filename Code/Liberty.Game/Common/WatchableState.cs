using System.Collections.Generic;

namespace Liberty.Game.Common;

public class WatchableState
{
    private List<BaseWatcher>? _watchers;

    public static int GoneCount { get; private set; }

    internal void Add(BaseWatcher watcher)
    {
        List<BaseWatcher> watchers = _watchers ??= [];
        watcher.WatchIndex = watchers.Count;
        watchers.Add(watcher);
    }

    internal void Remove(BaseWatcher watcher)
    {
        if (_watchers is not { } watchers)
        {
            return;
        }
        BaseWatcher last = watchers[^1];
        watchers[watcher.WatchIndex] = last;
        last.WatchIndex = watcher.WatchIndex;
        watchers.RemoveAt(watchers.Count - 1);
    }

    public void RaiseGone()
    {
        List<BaseWatcher>? watchers = _watchers;
        _watchers = null;
        if (watchers != null)
        {
            GoneCount++;
            foreach (BaseWatcher watcher in watchers)
            {
                watcher.Gone();
            }
        }
    }
}
