
namespace Liberty.Game.Common;

public partial class CheapSet<T, Compare>
{
    public StdVector<T>.Iterator begin()
    {
        return elems.begin();
    }

    public StdVector<T>.Iterator end()
    {
        return elems.end();
    }

    public int size()
    {
        return elems.size();
    }

    public StdVector<T>.Iterator find(T value)
    {
        for (StdVector<T>.Iterator it = elems.begin(); it != elems.end(); ++it)
        {
            if (StdEqual<T>.Default.Equals(it.Value, value))
            {
                return it;
            }
        }
        return elems.end();
    }

    public bool contains(T value)
    {
        return find(value) != end();
    }

    public void clear()
    {
        elems.clear();
    }

    public StdPair<StdVector<T>.Iterator, bool> insert(T value)
    {
        StdVector<T>.Iterator it = find(value);
        if (it == elems.end())
        {
            elems.push_back(value);
            return new StdPair<StdVector<T>.Iterator, bool>(find(value), true);
        }
        return new StdPair<StdVector<T>.Iterator, bool>(it, false);
    }

    public StdVector<T> elems = new();
}
