
namespace Liberty.Game.Common;

public partial class BaseWatcher
{
    public BaseWatcher()
    {
        watched = null;
        next = null;
    }

    protected virtual void Destruct()
    {
        set(null);
    }

    public void Delete() => Destruct();

    public void set(Watchable? watchable)
    {
        if (watchable != watched)
        {
            set_pointer(watchable);
        }
    }

    public void clear()
    {
        set(null);
    }

    public Watchable? watched;
    public BaseWatcher? next;
}

public partial class Watcher<T> : BaseWatcher
{
    public Watcher(T? @object = default)
    {
        set(@object);
    }

    public void CopyFrom(T? @object)
    {
        set(@object);
    }

    public void set(T? @object)
    {
        base.set((Watchable?)@object);
    }

    public T? get()
    {
        return (T?)watched;
    }
}
