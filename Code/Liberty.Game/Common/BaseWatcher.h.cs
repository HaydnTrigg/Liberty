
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

public partial class Watcher<T> : BaseWatcher, IClone<Watcher<T>>
{
    public Watcher(T? @object = default)
    {
        set(@object);
    }

    public Watcher<T> Clone()
    {
        Watcher<T> copy = new Watcher<T>();
        copy.set(get());
        return copy;
    }

    public Watcher<T> CopyFrom(T? @object)
    {
        set(@object);
        return this;
    }

    public Watcher<T> CopyFrom(Watcher<T> other)
    {
        return CopyFrom(other.get());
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
