namespace Liberty.Game.Common;

public class Watcher<T> : BaseWatcher
{
    public Watcher(T? @object = default)
    {
        Set(@object);
    }

    public void CopyFrom(T? @object)
    {
        Set(@object);
    }

    public void Set(T? @object)
    {
        base.Set((IWatchable?)@object);
    }

    public T? Get()
    {
        return (T?)Watched;
    }
}
